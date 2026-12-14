// Runs one Claude Code agent on a prompt file, unattended. The agent
// workflows in .github/workflows call it; it replaces the Sandcastle
// (Node) runner the factory was ported from.
//
//   dotnet run .factory/run-agent.cs -- <prompt.md> [--schema <schema.json> --output <answer.json>]
//
// A .NET 10 file-based app: no project file, and outside ePostIt.slnx, so the
// app's build and `dotnet format` never see it.
//
// - Every {{NAME}} in the prompt is replaced with the environment variable
//   NAME. A missing one stops the run before the agent starts.
// - With --schema, the agent ends by answering in JSON that matches that JSON
//   Schema (Claude Code's --json-schema validates it), and the answer is
//   written to --output. No answer is a failed run. The schema's
//   "description"s are what tell the agent what to put in each field.
// - CLAUDE_MODEL picks the model (default claude-opus-5-5). CLAUDE_PATH points
//   at the claude executable when it is not on the PATH.
// - The agent runs with its permission checks skipped, so it can use any tool
//   without a person to approve it. Only run this where that is acceptable:
//   on a throwaway CI runner, or on purpose.
// - Claude Code reports each step as a line of JSON. This prints the ones a
//   person reading the log wants: what the agent said, each tool it called,
//   each tool error, and the result. The exit code is 1 when the agent fails.

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

Console.OutputEncoding = new UTF8Encoding(false);

string? promptFile = null, schemaFile = null, outputFile = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--schema" when i + 1 < args.Length: schemaFile = args[++i]; break;
        case "--output" when i + 1 < args.Length: outputFile = args[++i]; break;
        case var arg when promptFile is null && !arg.StartsWith("--"): promptFile = arg; break;
        default: promptFile = null; i = args.Length; break;
    }
}
if (promptFile is null || (schemaFile is null) != (outputFile is null))
{
    Console.Error.WriteLine(
        "Usage: dotnet run .factory/run-agent.cs -- <prompt.md> [--schema <schema.json> --output <answer.json>]");
    return 2;
}

// On a CI runner there is no logged-in user to fall back on.
if (Environment.GetEnvironmentVariable("CI") == "true"
    && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAUDE_CODE_OAUTH_TOKEN"))
    && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
{
    Console.Error.WriteLine("Missing required env var: CLAUDE_CODE_OAUTH_TOKEN (or ANTHROPIC_API_KEY)");
    return 1;
}

var missing = new SortedSet<string>();
var prompt = Regex.Replace(File.ReadAllText(promptFile), @"\{\{(\w+)\}\}", match =>
{
    var name = match.Groups[1].Value;
    var value = Environment.GetEnvironmentVariable(name);
    if (string.IsNullOrEmpty(value)) missing.Add(name);
    return value ?? match.Value;
});
if (missing.Count > 0)
{
    Console.Error.WriteLine($"Missing required env var: {string.Join(", ", missing)} (used in {promptFile})");
    return 1;
}

// Minified, because it goes on the command line.
string? schema = null;
if (schemaFile is not null)
{
    using var schemaDoc = JsonDocument.Parse(File.ReadAllText(schemaFile));
    schema = Json(schemaDoc.RootElement, indented: false);
}

var model = Environment.GetEnvironmentVariable("CLAUDE_MODEL") is { Length: > 0 } m ? m : "claude-opus-5-5";
var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("CLAUDE_PATH") ?? "claude")
{
    RedirectStandardInput = true,
    RedirectStandardOutput = true,
    StandardInputEncoding = new UTF8Encoding(false),
    StandardOutputEncoding = Encoding.UTF8,
};
foreach (var arg in new[]
{
    "--print", "--verbose", "--dangerously-skip-permissions",
    "--output-format", "stream-json", "--model", model,
})
{
    start.ArgumentList.Add(arg);
}
if (schema is not null)
{
    start.ArgumentList.Add("--json-schema");
    start.ArgumentList.Add(schema);
}

Console.WriteLine($"[run-agent] {promptFile} with {model}");
using var claude = Process.Start(start) ?? throw new InvalidOperationException("Could not start claude.");

// The prompt goes in on stdin: no command-line length limit, no quoting.
await claude.StandardInput.WriteAsync(prompt);
claude.StandardInput.Close();

var failed = false;
var sawResult = false;
string? answer = null; // the result's structured_output, when there is a schema
while (await claude.StandardOutput.ReadLineAsync() is { } line)
{
    switch (Report(line))
    {
        case Outcome.Succeeded: sawResult = true; break;
        case Outcome.Failed: sawResult = true; failed = true; break;
    }
}
await claude.WaitForExitAsync();

if (claude.ExitCode != 0) Console.Error.WriteLine($"[run-agent] claude exited with code {claude.ExitCode}.");
if (!sawResult) Console.Error.WriteLine("[run-agent] claude ended without a result.");
if (outputFile is not null && !failed && sawResult)
{
    if (answer is null)
    {
        Console.Error.WriteLine("[run-agent] The agent gave no structured answer.");
        failed = true;
    }
    else
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputFile))!);
        File.WriteAllText(outputFile, answer);
        Console.WriteLine($"[run-agent] Answer written to {outputFile}.");
    }
}
return claude.ExitCode != 0 || failed || !sawResult ? 1 : 0;

// One line of Claude Code's stream-json output, printed for a person.
Outcome Report(string line)
{
    JsonDocument doc;
    try
    {
        doc = JsonDocument.Parse(line);
    }
    catch (JsonException)
    {
        Console.WriteLine(line);
        return Outcome.None;
    }

    using (doc)
    {
        var root = doc.RootElement;
        switch (Text(root, "type"))
        {
            case "system" when Text(root, "subtype") == "init":
                Console.WriteLine($"[init] {Text(root, "model")} in {Text(root, "cwd")}");
                break;

            case "assistant":
                foreach (var part in Content(root))
                {
                    if (Text(part, "type") == "text") Console.WriteLine(Text(part, "text"));
                    else if (Text(part, "type") == "tool_use")
                        Console.WriteLine($"→ {Text(part, "name")}: {Summary(part.GetProperty("input"))}");
                }
                break;

            case "user":
                foreach (var part in Content(root))
                {
                    if (Text(part, "type") == "tool_result"
                        && part.TryGetProperty("is_error", out var isError) && isError.ValueKind == JsonValueKind.True)
                    {
                        Console.WriteLine($"  ✖ {Clip(ToolResultText(part), 400)}");
                    }
                }
                break;

            case "result":
                var error = root.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True;
                var seconds = root.TryGetProperty("duration_ms", out var ms) ? ms.GetDouble() / 1000 : 0;
                var cost = root.TryGetProperty("total_cost_usd", out var usd) ? usd.GetDouble() : 0;
                var turns = root.TryGetProperty("num_turns", out var n) ? n.GetInt32() : 0;
                Console.WriteLine(
                    $"[result] {Text(root, "subtype")}: {turns} turns, {seconds:0}s, ${cost:0.00}");
                if (root.TryGetProperty("structured_output", out var structured)
                    && structured.ValueKind == JsonValueKind.Object)
                {
                    answer = Json(structured, indented: true);
                }
                return error ? Outcome.Failed : Outcome.Succeeded;
        }
        return Outcome.None;
    }
}

static string Text(JsonElement element, string name) =>
    element.ValueKind == JsonValueKind.Object
    && element.TryGetProperty(name, out var value)
    && value.ValueKind == JsonValueKind.String
        ? value.GetString()!
        : "";

static IEnumerable<JsonElement> Content(JsonElement root) =>
    root.TryGetProperty("message", out var message)
    && message.TryGetProperty("content", out var content)
    && content.ValueKind == JsonValueKind.Array
        ? content.EnumerateArray().ToArray()
        : [];

// The one input field that says what a tool call does, or the input itself.
static string Summary(JsonElement input)
{
    foreach (var key in new[] { "command", "file_path", "pattern", "description", "prompt" })
    {
        if (Text(input, key) is { Length: > 0 } value) return Clip(value, 200);
    }
    return Clip(input.GetRawText(), 200);
}

static string ToolResultText(JsonElement part) =>
    part.TryGetProperty("content", out var content) switch
    {
        false => "",
        true when content.ValueKind == JsonValueKind.String => content.GetString()!,
        true => content.GetRawText(),
    };

static string Clip(string text, int max)
{
    var oneLine = text.ReplaceLineEndings(" ⏎ ");
    return oneLine.Length <= max ? oneLine : oneLine[..max] + "…";
}

static string Json(JsonElement element, bool indented)
{
    using var buffer = new MemoryStream();
    // Relaxed escaping keeps quotes, < and accented letters readable. The
    // output is a file and a command-line argument, never HTML.
    var options = new JsonWriterOptions
    {
        Indented = indented,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    using (var writer = new Utf8JsonWriter(buffer, options))
    {
        element.WriteTo(writer);
    }
    return Encoding.UTF8.GetString(buffer.ToArray());
}

enum Outcome { None, Succeeded, Failed }
