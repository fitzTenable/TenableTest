// Program.cs
//
// Translation QA pipeline: translates UI strings with one Claude model and
// checks each result before accepting it.
//
// Flow for each string in Resources/Resources.json:
//     1. Translate into the target locale (translator model).
//     2. Code checks: not blank, placeholders match the source, within maxLength.
//     3. If the code checks pass, a second, stronger model reviews the
//        translation (evaluator model).
//     4. If either check fails, retry once, passing the failure reason back
//        to the translator.
//
// Output: translation_qa_report.md, token usage and cost per model, and one
// JSON line per string.
//
// How to run:
//     1. dotnet restore
//     2. Set your API key:  setx ANTHROPIC_API_KEY "<your key>"   (Windows)
//                           export ANTHROPIC_API_KEY="<your key>" (macOS/Linux)
//     3. dotnet run
//
// Built and tested against the Anthropic C# SDK, version 13.25.0.

using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Models.Messages;
using System.Text.Json.Serialization;

const string TranslatorModel = "claude-sonnet-5-6";
const string EvaluatorModel = "claude-opus-5-6";
const string TargetLocale = "fr-FR";
const string ResourcesPath = "Resources/Resources.json";

// --- 1. Load source strings from the external resources file ------------
// Source strings live in Resources.json, not in code, the same way they
// would arrive from a Phrase or Crowdin export.
var sourceStrings = LoadSourceStrings(ResourcesPath);

var client = new AnthropicClient(); // reads ANTHROPIC_API_KEY from environment
var results = new List<QaResult>();
var usageByModel = new Dictionary<string, TokenUsage>();

var placeholderPattern = new Regex(@"\{(\w+)\}");

foreach (var item in sourceStrings)
{
    string translation = await TranslateAsync(client, item.Text);
    var verdict = await JudgeAsync(item.Text, translation, item.MaxLength);
    var first = new Attempt(translation, verdict.Passed, verdict.Reasoning);
    Attempt? retry = null;

    if (!first.Passed)
    {
        // One retry, using the failure reason as feedback.
        translation = await TranslateAsync(client, item.Text, first.Reasoning);
        verdict = await JudgeAsync(item.Text, translation, item.MaxLength);
        retry = new Attempt(translation, verdict.Passed, verdict.Reasoning);
    }

    results.Add(new QaResult(item.Id, item.Text, first, retry));
}


var pricePerMTok = new Dictionary<string, (decimal Input, decimal Output)>
{
    [TranslatorModel] = (2m, 10m),
    [EvaluatorModel] = (4m, 20m),
};

var costLines = new List<string>();
decimal total = 0m;
foreach (var (model, u) in usageByModel)
{
    var price = pricePerMTok[model];
    decimal cost = (u.InputTokens * price.Input + u.OutputTokens * price.Output) / 1_000_000m;
    total += cost;
    costLines.Add($"{model}: {u.Calls} calls, {u.InputTokens} input tokens, {u.OutputTokens} output tokens, ${cost:F4}");
}
costLines.Add($"Total: ${total:F4}");
foreach (var line in costLines)
    Console.WriteLine(line);

var jsonOptions = new JsonSerializerOptions
{
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};

foreach (var r in results)
    Console.WriteLine(JsonSerializer.Serialize(r, jsonOptions));

WriteReport(results, costLines);

// --- Functions -----------------------------------------------------------

List<SourceString> LoadSourceStrings(string path)
{
    //Reads the resources file into SourceString records.
    //Kept separate from the translate and review logic, as an export step would be.
    if (!File.Exists(path))
    {
        throw new FileNotFoundException(
            $"Resources file not found: {path}. Expected a JSON array of " +
            "{ \"id\", \"text\", \"maxLength\" } entries.");
    }

    string json = File.ReadAllText(path);
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

    List<SourceString>? items;
    try
    {
        items = JsonSerializer.Deserialize<List<SourceString>>(json, options);
    }
    catch (JsonException ex)
    {
        throw new InvalidOperationException($"Failed to parse {path}: {ex.Message}", ex);
    }

    if (items is null || items.Count == 0)
        throw new InvalidOperationException($"Resources file {path} was empty or contained no entries.");

    // Need to validate each "item" to esnure its element parts are not null or contain just whitespace
    for (int i = 0; i < items.Count; i++)
    {
        var s = items[i];
        if (s is null || string.IsNullOrWhiteSpace(s.Id) || string.IsNullOrWhiteSpace(s.Text) || s.MaxLength <= 0)
        {
            throw new InvalidOperationException($"Entry {i} in {path} is missing id, text or a positive maxLength.");
        }
    }
    return items;
}

async Task<string> TranslateAsync(AnthropicClient client, string sourceText, string? feedback = null)
{
    // TRANSLATE step. If `feedback` is supplied, this is the 'optimizer'
    // re-generation pass, incorporating the evaluator's critique.
    string prompt = $"Translate the following UI string into {TargetLocale}. " +
                     "Preserve any {placeholder} tokens exactly as written. " +
                     $"Return only the translated string, nothing else.\n\nSource: {sourceText}";

    if (feedback is not null)
    {
        prompt += $"\n\nA previous translation attempt was rejected for this reason: " +
                  $"\"{feedback}\"\nProduce a corrected translation.";
    }

    var parameters = new MessageCreateParams
    {
        Model = TranslatorModel,
        MaxTokens = 1500,
        Messages = [new MessageParam(new UserMessageParam(prompt))],
    };

    var response = await client.Messages.Create(parameters);
    RecordUsage(TranslatorModel, response.Usage.InputTokens, response.Usage.OutputTokens);
    return ExtractText(response).Trim();
}

List<string> RunCodeChecks(string source, string translation, int maxLength)
{
    var problems = new List<string>();

    if (string.IsNullOrWhiteSpace(translation))
        problems.Add("Translation is empty.");

    var sourcePlaceholders = placeholderPattern.Matches(source).Select(m => m.Value).ToHashSet();
    var translationPlaceholders = placeholderPattern.Matches(translation).Select(m => m.Value).ToHashSet();
    if (!sourcePlaceholders.SetEquals(translationPlaceholders))
        problems.Add($"Placeholders differ. Source has: {string.Join(", ", sourcePlaceholders)}. " +
                     $"Translation has: {string.Join(", ", translationPlaceholders)}.");

    if (translation.Length > maxLength)
        problems.Add($"Translation is {translation.Length} characters; the limit is {maxLength}.");

    return problems;
}
async Task<EvalVerdict> JudgeAsync(string source, string translation, int maxLength)
{
    var problems = RunCodeChecks(source, translation, maxLength);
    if (problems.Count > 0)
        return new EvalVerdict(false, "Code check failed: " + string.Join(" ", problems));

    return await EvaluateAsync(client, source, translation, maxLength);
}

async Task<EvalVerdict> EvaluateAsync(AnthropicClient client, string sourceText, string translation, int maxLength)
{
    // REVIEW step. A different, stronger model than the translator judges
    // the translation against the rubric. Only called once the code checks
    // in JudgeAsync have passed, so no reviewer call is spent on a
    // translation that has already failed a mechanical check.
    string prompt = $$"""
        You are a translation QA reviewer for software UI strings.

        Source (English): {{sourceText}}
        Translation ({{TargetLocale}}): {{translation}}

        Placeholders and length have already been verified by code. Do not re-check them.
        The translation had to fit within {{maxLength}} characters, so accept
        shortening that is normal for a UI label of that size.

        Rubric:
        - The translation must carry the same meaning as the source
        - It must read naturally to a native speaker, not literally word-for-word

        Respond ONLY with valid JSON in this exact shape, no other text:
        {"passed": true or false, "reasoning": "one sentence explanation"}
        """;

    var parameters = new MessageCreateParams
    {
        Model = EvaluatorModel,
        MaxTokens = 1500,
        Messages = [new MessageParam(new UserMessageParam(prompt))],
    };

    var response = await client.Messages.Create(parameters);
    RecordUsage(EvaluatorModel, response.Usage.InputTokens, response.Usage.OutputTokens);
    string raw = ExtractText(response).Trim();

    try
    {
        var parsed = JsonSerializer.Deserialize<EvalVerdict>(raw,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return parsed ?? new EvalVerdict(false, $"Evaluator returned empty/null result: {raw}");
    }
    catch (JsonException)
    {
        // Model output is not guaranteed to be valid JSON, so an unparseable reply is treated as a failed review, not a crash.
        return new EvalVerdict(false, $"Evaluator returned unparseable output: {raw}");
    }
}

string ExtractText(object response)
{
    // A response's Content is a list of blocks, and the text block is not
    // guaranteed to be first, so this returns the first text block found.
    // Each entry wraps the actual block, which sits behind .Value.
    dynamic msg = response;
  
    foreach (var contentBlock in msg.Content)
    {
        if (contentBlock.Value is TextBlock textBlock)
            return textBlock.Text;
    }
    Console.WriteLine(msg.StopReason);
    throw new InvalidOperationException("No text block found in response content.");
}

void RecordUsage(string model, long inputTokens, long outputTokens)
{
    var current = usageByModel.GetValueOrDefault(model) ?? new TokenUsage(0, 0, 0);
    usageByModel[model] = new TokenUsage(
        current.Calls + 1,
        current.InputTokens + inputTokens,
        current.OutputTokens + outputTokens);
}

void WriteReport(List<QaResult> results, List<string> costLines, string path = "translation_qa_report.md")
{
    var lines = new List<string> { "# Translation QA Report\n" };

    foreach (var r in results)
    {
        var final = r.Retry ?? r.First;
        string status = final.Passed
            ? (r.Retry is null ? "PASS (first attempt)" : "PASS (after retry)")
            : "FAIL (after retry)";

        lines.Add($"## {r.StringId} — {status}");
        lines.Add($"- Source: `{r.Source}`");
        lines.Add($"- First attempt: `{r.First.Translation}` ({(r.First.Passed ? "approved" : "rejected")})");
        lines.Add($"  - Reason: {r.First.Reasoning}");

        if (r.Retry is not null)
        {
            lines.Add($"- Retry: `{r.Retry.Translation}` ({(r.Retry.Passed ? "approved" : "rejected")})");
            lines.Add($"  - Reason: {r.Retry.Reasoning}");
        }
        lines.Add("");
    }
    lines.Add("## Token usage and cost");
    foreach (var line in costLines)
        lines.Add($"- {line}");
    File.WriteAllText(path, string.Join("\n", lines));
    Console.WriteLine($"Report written to {path}");
}

// --- Types -----------------------------------------------------------

record SourceString(string Id, string Text, int MaxLength);

record EvalVerdict(bool Passed, string Reasoning);

 record Attempt(string Translation, bool Passed, string Reasoning);
record QaResult(string StringId, string Source, Attempt First, Attempt? Retry);

record TokenUsage(int Calls, long InputTokens, long OutputTokens);