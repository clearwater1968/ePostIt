# Workflow Agents on GitHub

Some work in this repository can be done by an AI agent (Claude Code) on
GitHub, instead of by a person. You ask for it by adding a label to an issue
or a pull request. The agent then works on its own on a GitHub machine. When it
is done, you see its work on GitHub: new code, comments, or a pull request. A
person always checks the work and decides whether to merge it.

There are three remote agents today:

| Agent | Label | Add it to | What you get back | Details |
| --- | --- | --- | --- | --- |
| Explorer | `agent:explore` | one or more issues | a comment with findings on each issue, duplicates closed, and easy calls handed to the implementer | [agent-explore.md](./agent-explore.md) |
| Implementer | `agent:implement` | an issue | a draft pull request with the code for the issue, handed to the reviewer | [agent-implement.md](./agent-implement.md) |
| Reviewer | `agent:review` | a pull request | fixes, a review comment, notes on lines of code, the pull request marked "ready for review", and merged when it passes and is low-risk | [agent-review.md](./agent-review.md) |

They hand work to each other: label an issue `agent:explore`. If the
explorer finds it an easy call, it adds `agent:implement` itself; otherwise a
person answers its questions and adds `agent:implement`. The implementer adds
`agent:review` to the pull request it opens, so the reviewer starts on its
own. The reviewer merges the pull request itself when the review passed, the
change can be undone by reverting it, its blast radius is not large, and it
found no missing rules. Otherwise a person reads it and decides. So one
label on an easy issue can take it all the way to a merge with nobody asked
in between.

You can also start any agent on its own with its label, for example
`agent:review` on a pull request a person wrote.

```mermaid
flowchart LR
    I[Issue] -- "agent:explore" --> EX[Explorer]
    EX -- "easy-call: agent:implement" --> IM[Implementer]
    EX -- "needs-a-human" --> H([A person decides])
    H -- "agent:implement" --> IM
    IM --> PR[Draft pull request]
    PR -- "agent:review, added by the implementer" --> RV[Reviewer]
    RV -- "every merge rule holds" --> M([Merged])
    RV -- "otherwise" --> R[Pull request, reviewed]
    R --> P([A person reads it and decides])
```

## What all agents have in common

### They are started by one program

Each agent runs in a GitHub Actions workflow, a file in `.github/workflows/`.
One step in that workflow starts the agent with this command:

```text
dotnet run .factory/run-agent.cs -- <prompt.md>
```

`.factory/run-agent.cs` is a short C# program. It does four things:

1. It reads the agent's instructions (the prompt file) and fills in the
   blanks, such as `{{FACTORY_DIR}}`, from the workflow's settings. If a blank
   has no value, it stops before the agent starts.
2. It starts Claude Code and gives it the instructions. Claude Code runs
   without asking anyone for permission, because nobody is watching.
3. It prints a short, readable log of what the agent does (see [Logs](#logs)).
4. It reports whether the agent succeeded. If the agent failed, the workflow
   step fails too.

An agent can also be asked to finish with an answer in a fixed format (JSON).
The explorer uses this for its plan, and the reviewer to list the problems
it could not fix. The command then
gets two more parts: `--schema <format file> --output <answer file>`.

`run-agent.cs` has its own tests, which cost nothing to run. See
[../factory-runner-tests.md](../factory-runner-tests.md).

### Each agent has its own instructions

Each agent's instructions are in `.factory/<agent>/prompt.md`. The
instructions tell the agent which skills to use. Skills are written guides in
`.claude/skills/`, for example how to write tests first, or how to review code.

### Every commit is checked

Before the agent starts, the workflow switches on the project's commit check,
`.githooks/pre-commit`. Every time the agent commits, the check makes sure the
code is formatted, builds, and passes all tests. If not, the commit is refused
and the agent has to fix its work first. The agent is not allowed to skip the
check or change it. It also may not change the files that run the agents:
`.github/`, `.factory/` and `.claude/`.

### Labels show what is happening

When a run starts, it removes the label that started it. To run the agent
again, add the label again.

| Label | Who adds it | What it means |
| --- | --- | --- |
| `agent:explore`, `agent:implement`, `agent:review` | a person (the explorer also adds `agent:implement`, and the implementer adds `agent:review`) | "Please run this agent here." |
| `agent:in-progress` | the workflow, when it starts | An agent is working on this now. It is removed at the end of every run, whether the run worked or not. |
| `agent:blocked` | the workflow | Something went wrong, or a person needs to decide something. The run's comment explains what. |
| `needs-a-human` | the explorer | The explorer stopped here: a person has to answer its open questions, then add `agent:implement`. |

Only people with write access to the repository can add labels. So only they
can start an agent.

### Setting up the labels

A new copy of the repository has none of these labels, and no workflow can
create the label that starts it. Run the setup script once, from the
repository's folder:

```powershell
./.github/setup-labels.ps1
```

It creates every label above, with its colour and description, and updates
any that already exist, so it is safe to run again. Add `-DryRun` to see what
it would do without changing anything, and `-Repo OWNER/NAME` to set up
another repository. It needs the GitHub CLI (`gh`), signed in with an account
that can manage labels.

### Two secret keys

The workflows need two secrets, stored in the repository's settings on GitHub:

| Secret | Used for |
| --- | --- |
| `CLAUDE_CODE_OAUTH_TOKEN` | Lets the agent use Claude. Only the step that runs the agent gets it. |
| `FACTORY_PAT` | Lets the workflow change things on GitHub: labels, comments, pushes and pull requests. Only the steps that do those things get it. The agent's step does not. |

The agent runs on the same machine as these steps, so keeping the GitHub key
away from it makes misuse harder, but not impossible. What really keeps it
safe is that only trusted people can add the labels, and only their comments
reach the agent.

## Watching a run

### While it runs

- The issue or pull request has the label `agent:in-progress`.
- On GitHub, open the **Actions** tab and pick the workflow on the left:
  **Agent — Explore The Tickets**, **Agent — Implement A Ticket** or
  **Agent — Review A Pull Request**.
- In a terminal:

  ```powershell
  gh run list --workflow agent-implement.yml
  ```

  ```powershell
  gh run watch
  ```

### When it has finished

- The workflow writes a comment on the issue or pull request. It says whether
  the run worked and links to the run's log.
- `agent:in-progress` is gone. `agent:blocked` is there if something went
  wrong.
- If the run failed, GitHub emails the person who started it (unless they
  turned this off).

You may see an extra run marked **skipped** next to each real run. That is
normal. The workflow's own label change (`agent:in-progress`) starts the
workflow again, but the second run sees that it isn't the right label and
stops straight away.

### Logs

Open the run on GitHub and expand the step that runs the agent: "Explore" for
the explorer, "Build the ticket" for the implementer, "Review the pull
request" for the reviewer.
Each line shows one thing the agent did:

```text
[run-agent] .factory/implement/prompt.md with claude-opus-5-5   which agent and model
[init] claude-opus-5-5 in D:\a\ePostIt\ePostIt                  Claude Code started
→ Bash: dotnet test ePostIt.slnx …                               the agent used a tool
  ✖ Exit code 1 …                                                a tool reported an error
Red. Now the minimal change:                                     the agent explains its next move
[result] success: 16 turns, 138s, $0.64                          how it ended, how long, what it cost
```

To read a whole log in a terminal:

```powershell
gh run view <run id> --log
```

To see only the steps that failed:

```powershell
gh run view <run id> --log-failed
```

GitHub keeps logs for as long as the repository's Actions settings say. The
comment on the issue or pull request always links to the run.

## Adding another agent

A new agent follows the same pattern:

1. **A label**, `agent:<name>`. Add it, and any new state label, to
   `.github/setup-labels.ps1`, and run the script.
2. **A workflow**, `.github/workflows/agent-<name>.yml`, started by that
   label. Copy the label steps, the folder set-up, the commit check and the
   handling of the secrets from one of the existing workflows.
3. **Instructions**, `.factory/<name>/prompt.md`. Say which skills to use and
   what the agent must leave behind. If the workflow needs an answer in a
   fixed format, add a format file and use `--schema`.
4. **A page here**, `docs/agents/agent-<name>.md`, with the same sections as
   the other pages, and a row in the table at the top of this page.
5. **A paragraph in `CLAUDE.md`**, under "Agent factory".
