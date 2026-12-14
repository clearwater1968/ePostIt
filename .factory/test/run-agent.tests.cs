// Tests for .factory/run-agent.cs, without calling a model. Run them from the
// repository root after any change to the runner:
//
//   dotnet run .factory/test/run-agent.tests.cs
//
// Each test runs the runner the way the workflow does (`dotnet run
// .factory/run-agent.cs -- <prompt>`), with CLAUDE_PATH pointing at
// fake-claude.cmd. The fake saves the arguments and the prompt it was given,
// prints a stream, and exits with the code the test sets. stream.jsonl is a
// real Claude Code run (Haiku runs `exit 3` with Bash, then says DONE), cut
// down to the fields the runner reads. Record a fresh one when Claude Code
// changes its output:
//
//   "Use the Bash tool to run the command: exit 3`nThen reply with the word DONE." |
//     claude --print --verbose --output-format stream-json --model claude-haiku-5-5 --allowedTools Bash
//
// Like the runner, this is a file-based app outside ePostIt.slnx, so the
// pre-commit hook does not run it. Windows only, like the workflow's runner.
// Exit code 0 when every test passes.

using System.Diagnostics;
using System.Text;

Console.OutputEncoding = new UTF8Encoding(false);

var root = Directory.GetCurrentDirectory();
var runner = Path.Combine(root, ".factory", "run-agent.cs");
var here = Path.Combine(root, ".factory", "test");
if (!File.Exists(runner))
{
    Console.Error.WriteLine("Run this from the repository root: dotnet run .factory/test/run-agent.tests.cs");
    return 2;
}

var recorded = File.ReadAllLines(Path.Combine(here, "stream.jsonl"));
var work = Directory.CreateTempSubdirectory("run-agent-tests-").FullName;
var failures = new List<string>();

Test("A recorded run prints the agent's steps and succeeds", () =>
{
    var run = Run(stream: recorded);
    Expect(run.ExitCode == 0, $"exit code {run.ExitCode}, expected 0");
    foreach (var line in new[]
    {
        "[init] claude-haiku-5-5 in C:\\work\\ePostIt",
        "→ Bash: exit 3",
        "  ✖ Exit code 3",
        "DONE",
        "[result] success: 2 turns, 8s, $0.00",
    })
    {
        Expect(run.StdoutLines.Contains(line), $"no line \"{line}\" in the output");
    }
    Expect(!run.Stdout.Contains("rate_limit"), "printed an event the reader does not need");
});

Test("The prompt goes in on stdin with its variables filled in", () =>
{
    var run = Run(prompt: "Ticket in {{TICKET_DIR}}.", env: new() { ["TICKET_DIR"] = "C:\\factory" });
    Expect(run.Prompt.Trim() == "Ticket in C:\\factory.", $"claude got the prompt \"{run.Prompt.Trim()}\"");
});

Test("Claude runs unattended with stream-json output and the default model", () =>
{
    var run = Run();
    Expect(
        run.Args.Trim() == "--print --verbose --dangerously-skip-permissions --output-format stream-json --model claude-opus-5-5",
        $"claude got the arguments \"{run.Args.Trim()}\"");
});

Test("CLAUDE_MODEL picks the model", () =>
{
    var run = Run(env: new() { ["CLAUDE_MODEL"] = "claude-haiku-5-5" });
    Expect(run.Args.Contains("--model claude-haiku-5-5"), $"claude got the arguments \"{run.Args.Trim()}\"");
});

Test("A missing variable stops the run before claude starts", () =>
{
    var run = Run(prompt: "{{NOT_SET_B}} and {{NOT_SET_A}}");
    Expect(run.ExitCode == 1, $"exit code {run.ExitCode}, expected 1");
    Expect(run.Stderr.Contains("Missing required env var: NOT_SET_A, NOT_SET_B"), $"stderr was \"{run.Stderr.Trim()}\"");
    Expect(!run.ClaudeStarted, "claude was started");
});

Test("On CI a run without a Claude token stops before claude starts", () =>
{
    var run = Run(env: new() { ["CI"] = "true" });
    Expect(run.ExitCode == 1, $"exit code {run.ExitCode}, expected 1");
    Expect(run.Stderr.Contains("CLAUDE_CODE_OAUTH_TOKEN"), $"stderr was \"{run.Stderr.Trim()}\"");
    Expect(!run.ClaudeStarted, "claude was started");
});

Test("On CI an API key is enough", () =>
{
    var run = Run(env: new() { ["CI"] = "true", ["ANTHROPIC_API_KEY"] = "test-key" });
    Expect(run.ExitCode == 0, $"exit code {run.ExitCode}, expected 0");
});

Test("A result marked as an error fails the run", () =>
{
    var stream = recorded.Select(l => l.Contains("\"type\":\"result\"")
        ? l.Replace("\"is_error\":false", "\"is_error\":true").Replace("\"subtype\":\"success\"", "\"subtype\":\"error_during_execution\"")
        : l).ToArray();
    var run = Run(stream: stream);
    Expect(run.ExitCode == 1, $"exit code {run.ExitCode}, expected 1");
    Expect(run.Stdout.Contains("[result] error_during_execution"), "no error result line in the output");
});

Test("A run that ends without a result fails", () =>
{
    var run = Run(stream: recorded.Where(l => !l.Contains("\"type\":\"result\"")).ToArray());
    Expect(run.ExitCode == 1, $"exit code {run.ExitCode}, expected 1");
    Expect(run.Stderr.Contains("claude ended without a result"), $"stderr was \"{run.Stderr.Trim()}\"");
});

Test("Claude exiting with an error fails the run even after a good result", () =>
{
    var run = Run(stream: recorded, claudeExit: 3);
    Expect(run.ExitCode == 1, $"exit code {run.ExitCode}, expected 1");
    Expect(run.Stderr.Contains("claude exited with code 3"), $"stderr was \"{run.Stderr.Trim()}\"");
});

Test("A line that is not JSON is printed as it is", () =>
{
    var run = Run(stream: ["Warning: something claude printed", .. recorded]);
    Expect(run.StdoutLines.Contains("Warning: something claude printed"), "the line is missing from the output");
    Expect(run.ExitCode == 0, $"exit code {run.ExitCode}, expected 0");
});

Test("Without exactly one prompt file it prints the usage", () =>
{
    var run = Run(promptArgs: []);
    Expect(run.ExitCode == 2, $"exit code {run.ExitCode}, expected 2");
    Expect(run.Stderr.Contains("Usage:"), $"stderr was \"{run.Stderr.Trim()}\"");
});

Directory.Delete(work, recursive: true);
Console.WriteLine(failures.Count == 0 ? "All tests passed." : $"{failures.Count} failed: {string.Join("; ", failures)}");
return failures.Count == 0 ? 0 : 1;

void Test(string name, Action body)
{
    try
    {
        body();
        Console.WriteLine($"  pass  {name}");
    }
    catch (Exception e)
    {
        Console.WriteLine($"  FAIL  {name}: {e.Message}");
        failures.Add(name);
    }
}

static void Expect(bool condition, string why)
{
    if (!condition) throw new Exception(why);
}

// Runs run-agent.cs once against the fake claude.
RunResult Run(
    string prompt = "Say OK.",
    string[]? stream = null,
    int claudeExit = 0,
    Dictionary<string, string>? env = null,
    string[]? promptArgs = null)
{
    var dir = Directory.CreateDirectory(Path.Combine(work, Guid.NewGuid().ToString("N"))).FullName;
    var promptFile = Path.Combine(dir, "prompt.md");
    var streamFile = Path.Combine(dir, "stream.jsonl");
    var argsFile = Path.Combine(dir, "args.txt");
    var gotFile = Path.Combine(dir, "prompt-received.txt");
    File.WriteAllText(promptFile, prompt);
    File.WriteAllLines(streamFile, stream ?? recorded);

    var start = new ProcessStartInfo("dotnet")
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };
    foreach (var arg in new[] { "run", runner, "--" }.Concat(promptArgs ?? [promptFile]))
    {
        start.ArgumentList.Add(arg);
    }

    // Only what a test sets reaches the runner, not this machine's settings.
    foreach (var name in new[] { "CI", "CLAUDE_CODE_OAUTH_TOKEN", "ANTHROPIC_API_KEY", "CLAUDE_MODEL" })
    {
        start.Environment.Remove(name);
    }
    start.Environment["CLAUDE_PATH"] = Path.Combine(here, "fake-claude.cmd");
    start.Environment["FAKE_CLAUDE_STREAM"] = streamFile;
    start.Environment["FAKE_CLAUDE_EXIT"] = claudeExit.ToString();
    start.Environment["FAKE_CLAUDE_ARGS"] = argsFile;
    start.Environment["FAKE_CLAUDE_PROMPT"] = gotFile;
    foreach (var (name, value) in env ?? [])
    {
        start.Environment[name] = value;
    }

    using var process = Process.Start(start)!;
    var stderr = process.StandardError.ReadToEndAsync();
    var stdout = process.StandardOutput.ReadToEnd();
    process.WaitForExit();

    return new RunResult(
        process.ExitCode,
        stdout,
        stderr.Result,
        File.Exists(argsFile) ? File.ReadAllText(argsFile) : "",
        File.Exists(gotFile) ? File.ReadAllText(gotFile) : "",
        File.Exists(argsFile));
}

record RunResult(int ExitCode, string Stdout, string Stderr, string Args, string Prompt, bool ClaudeStarted)
{
    public string[] StdoutLines => Stdout.ReplaceLineEndings("\n").Split('\n');
}
