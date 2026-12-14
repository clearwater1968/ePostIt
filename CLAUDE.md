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

`.github/workflows/agent-implement.yml` builds an issue labelled
`agent:implement` and opens a draft pull request. It runs Claude Code through
`.factory/run-agent.cs`, a .NET file-based app
(`dotnet run .factory/run-agent.cs -- <prompt.md>`), with the prompt in
`.factory/implement/prompt.md`.

After changing `run-agent.cs`, run its tests from the repository root:
`dotnet run .factory/test/run-agent.tests.cs`. They replay a recorded Claude
Code stream through a fake `claude`, so they call no model and cost nothing.
The pre-commit hook does not run them;
`.github/workflows/factory-runner-tests.yml` does, on every push or pull
request that changes `.factory/`. See
[docs/factory-runner-tests.md](./docs/factory-runner-tests.md).
