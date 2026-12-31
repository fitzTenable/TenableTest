# Anthropic Translator-Evaluator: code walkthrough

Last updated: 31 December 2026

A step-by-step account of what `Program.cs` does, in execution order.

## At a glance

1. Load the source strings from `Resources/Resources.json`.
2. Create the objects the run needs.
3. For each source string: translate, judge, and retry once if the first attempt fails.
4. Work out token usage and cost per model, and print it.
5. Print one JSON line per result.
6. Write the QA report, including the cost.

---

## 1. Using statements

Bring in the libraries whose functionality the code refers to: JSON handling, regular expressions, and the Anthropic SDK.

## 2. Constants

| Constant | Value | Purpose |
|---|---|---|
| `TranslatorModel` | `claude-sonnet-5-6` | Model that produces the translations |
| `EvaluatorModel` | `claude-opus-5-6` | Model that reviews the translations |
| `TargetLocale` | `fr-FR` | Hardcoded target language |
| `ResourcesPath` | `Resources/Resources.json` | Relative path to the file holding the 5 source strings |

## 3. `LoadSourceStrings(ResourcesPath)`

Reads the resources file and returns the strings to translate.

1. **Check the file exists.**
   - If not: `FileNotFoundException` is thrown.
2. **Read the file.** `File.ReadAllText()` returns the file's contents as a plain string. Nothing is parsed yet.
3. **Set the options.** An `options` variable holds a `JsonSerializerOptions` instance with `PropertyNameCaseInsensitive` set to true.
4. **Declare the list.** `items` is a `List<SourceString>` that is allowed to be null.
5. **Parse.** `items = JsonSerializer.Deserialize<List<SourceString>>(json, options);`
   - Takes the `json` string, applies the options, and turns each JSON entry into one `SourceString` record in the list.
   - If a `JsonException` occurs, it is caught and an `InvalidOperationException` is thrown in its place.
6. **Check the list.** If `items` is null, or its `Count` is 0, an `InvalidOperationException` is thrown.
7. **Check each entry.** Every `SourceString` is checked: `Id` and `Text` must not be null or whitespace, and `MaxLength` must be greater than 0. Otherwise an `InvalidOperationException` is thrown.
8. **Return.** `items` is returned and becomes `sourceStrings`.

Any exception thrown here is not caught anywhere, so the program stops.

## 4. Objects created for the run

| Variable | What it is |
|---|---|
| `client` | `new AnthropicClient()`. Reads `ANTHROPIC_API_KEY` from the environment and builds a client object that can make requests to the LLM |
| `results` | `List<QaResult>`. One entry per source string |
| `usageByModel` | `Dictionary<string, TokenUsage>`. Running token totals for each model |
| `placeholderPattern` | `new Regex(@"\{(\w+)\}")`. Finds tokens such as `{user_name}` |

---

## 5. The main loop

`foreach (var item in sourceStrings)`

One pass handles one source string from start to finish.

### 5.1 `TranslateAsync(client, item.Text)`

1. **Receives** the Anthropic client object and `sourceText`, which is the `Text` property of the current entry. An optional, nullable string `feedback` is also present.
2. **Builds the prompt:**
   ```csharp
   string prompt = $"Translate the following UI string into {TargetLocale}. " +
                    "Preserve any {placeholder} tokens exactly as written. " +
                    $"Return only the translated string, nothing else.\n\nSource: {sourceText}";
   ```
3. **Checks `feedback`.** If it is not null, this is the optimizer (retry) call, and the prompt is extended with the rejection reason and a request for a corrected translation.
4. **Prepares the call.** A new `MessageCreateParams` is created and assigned to `parameters`:
   - `Model = TranslatorModel` (`claude-sonnet-5-6`)
   - `MaxTokens = 1500`
   - `Messages = [new MessageParam(new UserMessageParam(prompt))]`
5. **Calls the model.** `var response = await client.Messages.Create(parameters);` This is the call that generates the translation.
6. **Records usage.** `RecordUsage(TranslatorModel, response.Usage.InputTokens, response.Usage.OutputTokens);` records the model used and the input and output tokens.
7. **Returns** `ExtractText(response).Trim()`. See [ExtractText](#extracttext) below.

### 5.2 `JudgeAsync(item.Text, translation, item.MaxLength)`

`var verdict = await JudgeAsync(item.Text, translation, item.MaxLength);`

**First, the code checks.** `problems = RunCodeChecks(source, translation, maxLength)`

- If the translation is empty, add an entry to the problems list.
- If the source placeholders and the translation placeholders differ, add an entry to the problems list.
- If the translation is longer than `MaxLength`, add an entry to the problems list.

**Then, one of two paths:**

- **Problems found** (`problems.Count > 0`):
  - Return `new EvalVerdict(false, "Code check failed: ...")` with the problems listed.
  - The reviewer model is not called.
- **No problems:**
  - Call `EvaluateAsync(client, source, translation, maxLength)`.

#### `EvaluateAsync`

Uses a more detailed prompt, and the second model.

1. **Prepares the call.** A new `MessageCreateParams` is created and assigned to `parameters`:
   - `Model = EvaluatorModel` (`claude-opus-5-6`)
   - `MaxTokens = 1500`
   - `Messages = [new MessageParam(new UserMessageParam(prompt))]`
2. **Calls the model.** `var response = await client.Messages.Create(parameters);` This is the evaluator's call. It returns the review verdict, JSON with `passed` and `reasoning`, not a translation.
3. **Records usage.** `RecordUsage(EvaluatorModel, response.Usage.InputTokens, response.Usage.OutputTokens);`
4. **Extracts the reply.** `string raw = ExtractText(response).Trim();` See [ExtractText](#extracttext) below.
5. **Converts the evaluator's reply into a verdict:**
   ```csharp
   try
   {
       var parsed = JsonSerializer.Deserialize<EvalVerdict>(raw,
           new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
       return parsed ?? new EvalVerdict(false, $"Evaluator returned empty/null result: {raw}");
   }
   catch (JsonException)
   {
       return new EvalVerdict(false, $"Evaluator returned unparseable output: {raw}");
   }
   ```
   Model output is not guaranteed to be valid JSON, so an unparseable reply is treated as a failed review, not a crash.

### 5.3 Store the first attempt

`var first = new Attempt(translation, verdict.Passed, verdict.Reasoning);`

Stores the translation, the pass or fail value, and the reasoning that came back from `JudgeAsync`.

### 5.4 Prepare the retry slot

`Attempt? retry = null;`

### 5.5 Retry once if the first attempt failed

`if (!first.Passed)`

1. Repeat 5.1: `translation = await TranslateAsync(client, item.Text, first.Reasoning);`
   - The `Reasoning` value changes the prompt content in this second call.
2. Repeat 5.2: `verdict = await JudgeAsync(item.Text, translation, item.MaxLength);`
3. Repeat 5.3: `retry = new Attempt(translation, verdict.Passed, verdict.Reasoning);`

### 5.6 Save the result

`results.Add(new QaResult(item.Id, item.Text, first, retry));`

### ExtractText

Used by both `TranslateAsync` and `EvaluateAsync` to get the text out of a response.

- Goes through each content block in the response's `Content`.
- If a block is a `TextBlock`, returns its `Text`.
- If no `TextBlock` is found after every block has been checked, throws `InvalidOperationException`, which stops the application.

---

## 6. Token usage and cost

1. For each language model, works out the cost from its token usage and adds a line to `costLines`.
2. Adds a final line with the total.
3. Writes every line in `costLines` to the console. For example:

```
claude-sonnet-5-6: 6 calls, 463 input tokens, 88 output tokens, $0.0018
claude-opus-5-6: 5 calls, 1102 input tokens, 448 output tokens, $0.0134
Total: $0.0152
```

## 7. Results to the console

Writes one JSON line per result to the console.

## 8. `WriteReport(results, costLines)`

Writes each element of the `results` list to the markdown file `translation_qa_report.md`, followed by a "Token usage and cost" section holding the `costLines` entries. Then prints "Report written to translation_qa_report.md".
