Anthropic Translator-Evaluator - Walkthrough

1) Using statements of libraries whose functionality will be referenced by specific coding statements.
2) Constants
        - AI Anthropic specific models to be used
        - TargetLocale - hardcoded to fr-fr
        - ResourcesPath -relative path to Resources.json file that contains 5 resources and specifically 5 source strings for translation
3) LoadSourceStrings method called with input parameter the relative path to Resources.json containing the resources to be translated.
    - Validate the file in ResourcesPath exists
      If(not)
         Exception (FileNotFoundException) thrown
      If (yes)
        - The "File" class and ReadAllText() method reads the "Resources.json" file returning a string object containing all of the JSON elements.
        - An "options" variable is declared to hold an instance of JsonSerializerOptions (with JsonSerializerOptions property - PropertyNameCaseInsensitive set to true)
        - A "List" object record type "SourceString" declared (list is null allowable)
        - A call is made to: items = JsonSerializer.Deserialize<List<SourceString>>(json, options);
            - in summary it takes the "json" string and applies the "Deserialize" defined options then parses each substring element into the List<SourceString> list, one json assigned to the element of one SourceString record.
        - If a JSONException occurs it is caught and a InvalidOperationException is thrown.
        - A check to determine if the assigned to "items" variable is null or the Count property value for that variable == 0. 
        If either are true an "InvalidOperationException" is thrown.
        - NEW: An extra check just added to parse each "SourceString" item in the List - each element(item = "id", "Text" and "MaxLength") of the "SourceString" is compared to null or whitespace or MaxLength <= 0)
        - "items" object is returned as the last command of the "LoadSourceStrings" method. That returned object = "sourceStrings"
 
4) Instances of the following declared:
   var client = new AnthropicClient(); // reads ANTHROPIC_API_KEY from environment - and builds a client object that can make requests to the LLM
   var results = new List<QaResult>();
   var usageByModel = new Dictionary<string, TokenUsage>();
   var placeholderPattern = new Regex(@"\{(\w+)\}");	

5) foreach ("item" in List<SourceStrings> "sourceStrings")
   {
       Method "TranslateAsync" is called - the method is passed (client (Anthropic object instance), item.Text)

        5.1)   TranslateAsync - functionality
                a) function receives the in-memory Anthropic client object and as a second parameter, the sourceText which is Text property of the current entry. Optional string nullable variable feedback is also present
                b) declared string prompt = $"Translate the following UI string into {TargetLocale}. " +
                                    "Preserve any {placeholder} tokens exactly as written. " +
                                    $"Return only the translated string, nothing else.\n\nSource: {sourceText}";
                c) feedback is checked == null - if not NULL this is the Optimizer round call. 
                    prompt is updated requesting a new translation
                d) A call to Anthropic is prepared
                        - A new instance of Anthropic class MessageCreateParams is created and assigned to "var" parameters
                        Properties
                                - Model = TranslatorModel // ="claude-sonnet-5-6"
                                - MaxTokens = 1500
                                - Messages = [new MessageParam(new UserMessageParam(prompt))],
                e) A call: var response = await client.Messages.Create(parameters);//This is the call that generates the translations.
                f) RecordUsage (TranslatorModel, response.Usage.InputTokens, response.Usage.OutputTokens); //This 
                    records the model used by Anthropic call and the input and output tokens used.
                g) return ExtractText(response).Trim();
                    - this extracts the response(Content)
                    - traverse each "Content Block" in Content
                        - if "Content Block" == TextBlock
                            return "TextBlock".Text
                    - if no TextBlock found after each "Content Block" in Content is traverser - throw InvalidOperationException and quits the application.
        5.2) call ## JudgeAsync
                - var verdict = await JudgeAsync(item.Text, translation, item.MaxLength);
                - call problems = RunCodeChecks (source, translation, MaxLength)
                    - checks if Translation is Empty - if yes, add an entry to the Problems List<string>
                    - Checks Source placeholders = Translation placeholders - if no - add entry to the Problems List<string>
                    - if the translation is longer than MaxLength, add an entry to the Problems List<string>
                - if (problems) //Count > 0
                    return new EvalVerdict (false, "Code check failed %s", problems) //reviewer model isnot now called
                - else (problems.Count == 0)
                    call EvaluateAsync(client, source, translation, maxLength)
                    EvaluateAsync (more detailed updated prompt)
                    - A new instance of Anthropic class MessageCreateParams is created and assigned to "var" parameters. NOTE: "EvaluatorModel" (NEW)
                        Properties
                        - Model = EvaluatorModel // ="claude-opus-5-6"
                        - MaxTokens = 1500
                        - Messages = [new MessageParam(new UserMessageParam(prompt))],
                    - A call: var response = await client.Messages.Create(parameters);//This is the evaluator's call. It returns the review verdict, JSON with passed and reasoning, not a translation.
                    - RecordUsage(EvaluatorModel, response.Usage.InputTokens, response.Usage.OutputTokens);
                    //This records the model used by Anthropic call and the input and output tokens used.
                    - string raw = ExtractText(response).Trim();
                        - this extracts the response(Content)
                        - traverse each "Content Block" in Content
                        - if "Content Block" == TextBlock
                                return "TextBlock".Text
                        - no TextBlock - throw InvalidOperationException and quits the application.
                    //Next:Convert the evaluator's reply into a verdict
                    try
                    {
                        JsonSerializer.Deserialize<EvalVerdict>raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        - return parsed ?? new EvalVerdict(false, $"Evaluator returned empty/null result: {raw}");
                    }
                    catch (JsonException)
                    {
                        // Model output is not guaranteed to be valid JSON, so an unparseable reply is   treated as a failed	review, not a crash.
                        return new EvalVerdict(false, $"Evaluator returned unparseable output: {raw}");
                    }
         5.3) var first = new Attempt(translation, verdict.Passed, verdict.Reasoning);
                //Stores the "translation" string, the pass or fail "value" and the "Reasoning" value in "first" variable resulting from this call -> var verdict = await JudgeAsync(item.Text, translation, item.MaxLength);
         5.4) Attempt? retry = null;   
         5.5) if (!first.Passed)
                    - repeat call -> 5.1)  translation = await TranslateAsync(client, item.Text, first.Reasoning);
                       NOTE: The 'Reasoning' value changes the prompt content in tthis subsequent call
                    - repeat call -> 5.2) verdict = await JudgeAsync(item.Text, translation, item.MaxLength);
                    - repeat call -> 5.3)  retry = new Attempt(translation, verdict.Passed, verdict.Reasoning);
         5.6) results.Add(new QaResult(item.Id, item.Text, first, retry));
            
6) For each model, work out the cost and add a line to costLines. Add the total. Write out the token usage per language model to the 
   console. Write one JSON line per result to the console.
   e.g.
	claude-sonnet-5-6: 6 calls, 477 input tokens, 174 output tokens, $0.0027
	claude-opus-5-6: 5 calls, 1104 input tokens, 387 output tokens, $0.0122
	Total: $0.0149
7) WriteReport (results, costLines) 
   - write out each element of the "results" object list to a markdown file 'translation_qa_report.md' a
8) Write the results per result to the console.	
