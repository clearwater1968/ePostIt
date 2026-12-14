# The implementer: from issue to pull request

The implementer reads an issue and writes the code for it. It writes the
tests first, then the code, and commits its work. At the end you get a draft
pull request, which it hands straight to the reviewer by adding
`agent:review`. A person reads it after the review and decides whether to
merge.

- **Workflow file:** `.github/workflows/agent-implement.yml`
- **Instructions:** `.factory/implement/prompt.md`
- **Skills it is told to use:** `tdd` (write the tests first) and `pr` (write
  the pull request description)
- **Time limit:** 45 minutes

What all agents have in common is described in [README.md](./README.md).

## How to start it

Add the label **`agent:implement`** to an **issue**.

- If the issue already has a run going, the new run waits for it to finish.
  Runs are never stopped halfway.
- Each run works on its own new branch, `agent/issue-<issue number>-<run
  number>`. A second try never mixes with the first.
- To try again, add `agent:implement` again.

## What the agent reads

- **The issue:** its title, its description, and the comments from people with
  write access to the repository. The workflow's own status comments are left
  out. The workflow saves all this as a file called `ticket.md`.
- **The project's rules:** `CLAUDE.md`, `CODING_STANDARDS.md`,
  `docs/GLOSSARY.md`, and the decision records in `docs/adr/` for the area it
  changes.
- **The code**, which it explores on its own.

Write the issue as if for a colleague who can't ask you any questions. Nobody
is there to answer the agent. When it has to choose something, it chooses on
its own and explains the choice in the pull request description.

## What happens during a run

```mermaid
flowchart TD
    L["A person adds agent:implement"] --> T["Labels: agent:implement and agent:blocked removed,<br/>agent:in-progress added"]
    T --> S["Machine prepared: code downloaded,<br/>.NET 10 installed, app built once,<br/>Claude Code installed"]
    S --> B["New branch made;<br/>commit check switched on"]
    B --> K["The issue saved as ticket.md"]
    K --> A["The agent works<br/>(step: Build the ticket)"]
    A --> C{"Did the agent commit,<br/>and leave nothing uncommitted?"}
    C -- yes --> P["Branch pushed to GitHub"]
    P --> D["Draft pull request opened"]
    D --> H{"agent:review added<br/>to the pull request?"}
    H -- yes --> RV(["The reviewer starts"])
    H -- yes --> R["Comment on the issue: success"]
    H -- no --> F
    C -- no --> F["Label agent:blocked added"]
    A -- "agent failed" --> F
    F --> R2["Comment on the issue: failure, and how to try again"]
    R --> E["Label agent:in-progress removed"]
    R2 --> E
```

While the agent works, it:

1. reads the issue and the project's rules
2. runs the tests, to know how many pass before it starts
3. repeats, for each thing the issue asks for:
   - writes a test that fails, because the feature isn't there yet
   - changes the code until the test passes
4. commits its work. The commit check runs the format check, the build and the
   tests. If one fails, the agent fixes the problem and commits again.
5. writes the pull request description, using the `pr` skill. If it took
   screenshots, it saves them as PNG files in the `evidence` folder.

## What you get back

**When it works:**

- **A draft pull request.** It has the same title as the issue. The
  description is the one the agent wrote. The workflow adds three things to
  it: "Closes #N", so merging also closes the issue; a link to the run; and a
  note that the reviewer has been asked to read it. Any screenshots are
  attached.
- **The label `agent:review` on the pull request**, which starts the
  reviewer (see [agent-review.md](./agent-review.md)). The pull request stays
  a draft until the reviewer has posted its verdict.
- **Commits** that each passed the format check, the build and the tests.
- **A comment on the issue**, "Implementer run **success**", with links to the
  log and the pull request.

**When it fails:**

- no pull request
- the label **`agent:blocked`** on the issue
- a comment, "Implementer run **failure**", with a link to the log and the
  words "Re-add `agent:implement` to retry"

A run fails if the agent fails, if it doesn't commit anything, or if it
leaves changes that it didn't commit.

**When only the hand-off to the reviewer fails:**

The pull request exists, but `agent:review` could not be added. The issue
gets `agent:blocked` and a comment with a link to the pull request that says
"Add `agent:review` to it to have it reviewed". Don't re-add
`agent:implement`: that would build a second pull request.

## How the labels on the issue change

```mermaid
stateDiagram-v2
    [*] --> implement: a person adds agent:implement
    implement --> in_progress: the run starts
    in_progress --> done: it worked
    in_progress --> blocked: it failed
    blocked --> implement: a person adds agent:implement again
    done --> [*]
    note right of done: no agent label; the comment links to the draft pull request, which now has agent:review
```

## Watching a run and reading the log

- While it runs, the issue has `agent:in-progress`. On the **Actions** tab,
  the workflow is called **Agent — Implement A Ticket**.
- The step **Build the ticket** has the agent's own log.
- The step **Read the ticket** shows exactly what the agent was given. If the
  agent built the wrong thing, look here first.
- If the run failed after the agent finished, the step **Check the agent
  committed** says why: no commit, or changes left uncommitted.
- The step **Hand the pull request to the reviewer** adds `agent:review`. If
  it is red, the pull request was opened but the reviewer did not start.

```powershell
gh run list --workflow agent-implement.yml
```

## An example

Issue #4, "Add pink to the palette":

| | |
| --- | --- |
| Time from label to draft pull request | 4 min 26 s, of which the agent worked 2 min 37 s |
| The agent's work | Claude Opus, 16 turns, 138 s, cost $0.64 |
| Result | draft pull request #5, 5 files changed, tests up from 101 to 113, all passing |

## Files

| File | What it is for |
| --- | --- |
| `.github/workflows/agent-implement.yml` | The workflow: labels, preparing the machine, running the agent, pushing, the pull request, the hand-off to the reviewer, the comment. |
| `.factory/implement/prompt.md` | The agent's instructions. |
| `.factory/run-agent.cs` | Starts Claude Code and writes the log. |
| `.claude/skills/tdd/`, `.claude/skills/pr/` | The two skills the instructions name. |
| `.githooks/pre-commit` | The commit check: format, build and tests. |
