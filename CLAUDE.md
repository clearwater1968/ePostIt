# ePostIt

Sticky notes on the Windows desktop: a .NET 10 WinForms app (`ePostIt/`) with
xUnit tests (`ePostIt.Tests/`).

Read [docs/GLOSSARY.md](./docs/GLOSSARY.md) for the domain words, and the ADRs
in [docs/adr/](./docs/adr/) before changing the area they cover. Coding rules
are in [CODING_STANDARDS.md](./CODING_STANDARDS.md).

## Verification checks

Run these before you report a change as complete:

1. `dotnet format ePostIt.slnx --verify-no-changes`
2. `dotnet build ePostIt.slnx`
3. `dotnet test ePostIt.slnx`

The pre-commit hook (`.githooks/pre-commit`) runs all three. Turn it on in a
fresh clone with `git config core.hooksPath .githooks`.

## Agent factory

[docs/agents/](./docs/agents/README.md) explains each agent: its trigger,
output, labels, and how to monitor it. Add a page there for each new agent.
`.github/setup-labels.ps1` creates every label the workflows use; add a new
agent's labels to it.

`.github/workflows/agent-implement.yml` builds an issue labelled
`agent:implement` and opens a draft pull request. It runs Claude Code through
`.factory/run-agent.cs`, a .NET file-based app
(`dotnet run .factory/run-agent.cs -- <prompt.md>`), with the prompt in
`.factory/implement/prompt.md`. It then labels that pull request
`agent:review`, which starts the reviewer.

`.github/workflows/agent-explore.yml` explores every open issue labelled
`agent:explore` as one batch: it posts its findings on each issue, closes
duplicates, and labels easy calls `agent:implement`, which starts the
implementer. The agent only reads; a separate job with no agent checks its
plan and writes to GitHub. Its prompt and plan schema are in
`.factory/explore/`.

`.github/workflows/agent-review.yml` reviews a pull request labelled
`agent:review`: it fixes what it can as commits, posts a verdict and inline
comments, and marks the PR ready. It then merges the PR, unasked, only when
its answer says Standards and Spec PASS, a two-way door, a blast radius that
is not large, and no missing rules. Its prompt, answer schema and the script
that turns the answer into a GitHub review are in `.factory/review/`. The
runner's `--schema <schema.json> --output <answer.json>` is how an agent
returns structured output.

After changing `run-agent.cs`, run its tests from the repository root:
`dotnet run .factory/test/run-agent.tests.cs`. They replay a recorded Claude
Code stream through a fake `claude`, so they call no model and cost nothing.
The pre-commit hook does not run them;
`.github/workflows/factory-runner-tests.yml` does, on every push or pull
request that changes `.factory/`. See
[docs/factory-runner-tests.md](./docs/factory-runner-tests.md).
