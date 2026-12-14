// Turns the review agent's unfixed findings into the request body for
// POST /repos/{owner}/{repo}/pulls/{n}/reviews: one review, event COMMENT,
// with an inline comment on each finding's file and line.
//
//   dotnet run .factory/review/build-review.cs -- <comments.json> <review-request.json>
//
// <comments.json> is the agent's answer, shaped by review-schema.json.
// BASE_REF (from the environment) is the PR's base branch.
//
// GitHub rejects a whole review if one comment sits on a line outside the
// diff, so every comment that is not on a line in a hunk of
// `git diff origin/<BASE_REF>...HEAD` (new side) is dropped, with a note in
// the log. The diff is taken after the agent's commits, which is what the
// comments are anchored to.

using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run .factory/review/build-review.cs -- <comments.json> <review-request.json>");
    return 2;
}
var baseRef = Environment.GetEnvironmentVariable("BASE_REF");
if (string.IsNullOrEmpty(baseRef))
{
    Console.Error.WriteLine("Missing required env var: BASE_REF");
    return 1;
}

var hunks = DiffLines(Git("diff", $"origin/{baseRef}...HEAD"));
var head = Git("rev-parse", "HEAD").Trim();

using var answer = JsonDocument.Parse(File.ReadAllText(args[0]));

using var buffer = new MemoryStream();
using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions
{
    Indented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
}))
{
    json.WriteStartObject();
    json.WriteString("commit_id", head);
    json.WriteString("event", "COMMENT");
    json.WriteString("body",
        "The findings this review left for you, on their lines. The verdict is in its own comment.");
    json.WriteStartArray("comments");
    var kept = 0;
    foreach (var comment in answer.RootElement.GetProperty("comments").EnumerateArray())
    {
        var path = comment.GetProperty("path").GetString()!.Replace('\\', '/');
        var line = comment.GetProperty("line").GetInt32();
        if (!(hunks.TryGetValue(path, out var lines) && lines.Contains(line)))
        {
            Console.Error.WriteLine($"Dropping the comment on {path}:{line}: not in the diff.");
            continue;
        }
        json.WriteStartObject();
        json.WriteString("path", path);
        json.WriteNumber("line", line);
        json.WriteString("side", "RIGHT");
        json.WriteString("body", comment.GetProperty("body").GetString());
        json.WriteEndObject();
        kept++;
    }
    json.WriteEndArray();
    json.WriteEndObject();
    Console.WriteLine($"{kept} inline comment(s) on the diff.");
}
File.WriteAllText(args[1], Encoding.UTF8.GetString(buffer.ToArray()));
return 0;

static string Git(params string[] arguments)
{
    var start = new ProcessStartInfo("git")
    {
        RedirectStandardOutput = true,
        StandardOutputEncoding = Encoding.UTF8,
    };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var git = Process.Start(start) ?? throw new InvalidOperationException("Could not start git.");
    var output = git.StandardOutput.ReadToEnd();
    git.WaitForExit();
    if (git.ExitCode != 0)
    {
        throw new InvalidOperationException($"git {string.Join(' ', arguments)} exited with code {git.ExitCode}.");
    }
    return output;
}

// The lines GitHub accepts an inline review comment on: every line in a hunk
// of the diff, on the new side, per file.
static Dictionary<string, HashSet<int>> DiffLines(string diff)
{
    var files = new Dictionary<string, HashSet<int>>();
    var inHeader = false;
    HashSet<int>? lines = null;
    var next = 0;

    foreach (var raw in diff.Split('\n'))
    {
        var line = raw.TrimEnd('\r');
        if (line.StartsWith("diff --git "))
        {
            inHeader = true;
            lines = null;
            continue;
        }
        if (inHeader)
        {
            if (line.StartsWith("+++ b/"))
            {
                lines = [];
                files[line["+++ b/".Length..]] = lines;
            }
            if (!line.StartsWith("@@")) continue;
            inHeader = false;
        }
        var hunk = Regex.Match(line, @"^@@ -\d+(?:,\d+)? \+(\d+)(?:,\d+)? @@");
        if (hunk.Success)
        {
            next = int.Parse(hunk.Groups[1].Value);
            continue;
        }
        if (lines is not null && (line.StartsWith('+') || line.StartsWith(' ')))
        {
            lines.Add(next);
            next++;
        }
    }

    return files;
}
