# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A proof-of-concept translate → evaluate pipeline (`Program.cs`) that integrates the Claude/Anthropic API into an "evaluator-optimizer" agentic workflow. It's the C#/.NET counterpart to a `translation_qa_pipeline.py` script, built as a hands-on demonstration of LLM integration into a localization engineering workflow (in the shape of a Phrase/Crowdin TMS integration, with an LLM standing in for the TMS step).

## Commands

- Restore dependencies: `dotnet restore`
- Run the pipeline: `dotnet run`
- Build (Release, as CI does): `dotnet build TranslationQaPipeline.csproj --no-restore --configuration Release`
- Validate `Resources/Resources.json` is well-formed JSON (as CI does): `python3 -m json.tool Resources/Resources.json`

There is no test suite in this repo.

Before running, set `ANTHROPIC_API_KEY` in the environment (the `AnthropicClient` reads it implicitly):
- Windows: `setx ANTHROPIC_API_KEY "<your key>"`
- macOS/Linux: `export ANTHROPIC_API_KEY="<your key>"`

## Architecture

Single top-level-statements file (`Program.cs`, target `net8.0`), structured as a linear pipeline over entries loaded from `Resources/Resources.json`:

1. **Load** — `LoadSourceStrings` deserializes `Resources/Resources.json` (array of `{id, text, maxLength}`) into `SourceString` records. This file is copied to the output directory on build (see the `.csproj` `CopyToOutputDirectory` item), so `dotnet run`/`build`/`publish` all find it relative to the executable.
2. **Translate** — `TranslateAsync` sends one source string to Claude (`Model = "claude-sonnet-5"`, hardcoded `TargetLocale = "fr-FR"`), instructing it to preserve `{{placeholder}}` tokens.
3. **Evaluate** — `EvaluateAsync` makes an *independent* second model call acting as a QA reviewer, checking placeholder preservation, max length, and natural phrasing, returning a `{"passed", "reasoning"}` JSON verdict (`EvalVerdict`).
4. **Optimize (retry loop)** — if the verdict fails, `TranslateAsync` is called again with the evaluator's `reasoning` fed back in as feedback, then re-evaluated once. This one-retry feedback loop is the "evaluator-optimizer" pattern the whole PoC exists to demonstrate.
5. **Report** — `WriteReport` writes `translation_qa_report.md` (pass/fail, source, translation, reasoning, whether retried per string), and results are also dumped as JSON lines to stdout.

Key gotcha documented in-line: `ExtractText` pulls the response text out via `dynamic`, because the SDK's `Content` blocks are a discriminated union (text / tool_use / tool_result) and the text variant lives behind `.Value`, not directly on the content item.

### CI (`.github/workflows/ci.yml`)

Triggers **only** on pushes to `main` that touch `Resources/Resources.json` (plus manual `workflow_dispatch`) — edits to `Program.cs` or the `.csproj` do not trigger it. The job validates the JSON, restores, builds in Release, runs the pipeline against the real Anthropic API (`ANTHROPIC_API_KEY` from repo secrets), and uploads `translation_qa_report.md` as a build artifact.

## Known caveats (from in-code notes)

- The `Anthropic` NuGet package is pinned to `Version="*"` — it's a beta SDK with an actively evolving surface. Type names (`AnthropicClient`, `MessageCreateParams`, `TextBlock`, etc.) and the `.Content[i].Value` access pattern in `ExtractText` may need to be re-verified against the current SDK when it changes.
- As of SDK `13.25.0`, `MessageParam` is a discriminated-union wrapper (mirroring the response-side `Content` blocks `ExtractText` unwraps) — it has no parameterless constructor and `Role`/`Content` are read-only. Build a user message with `new MessageParam(new UserMessageParam(promptText))` (relies on `UserMessageParam`'s implicit `string` → `MessageContentParam` conversion), not an object initializer. If a future SDK bump breaks this again, reflect on the installed `Anthropic.dll` (`~/.nuget/packages/anthropic/<version>/lib/net8.0/Anthropic.dll`) to find the current constructor shape rather than guessing from docs.
- `Model` and `TargetLocale` are hardcoded constants at the top of `Program.cs`, not CLI args or config.
