# The explorer: looking at issues before anyone builds them

The explorer reads new issues before anyone builds them. It checks what each
issue claims against the code, finds duplicates, and writes its findings as a
comment on each issue. Then it decides what happens next: an issue that is an
easy call goes straight to the implementer, and anything else waits for a
person. The explorer never changes code.

- **Workflow file:** `.github/workflows/agent-explore.yml`
- **Instructions:** `.factory/explore/prompt.md`
- **Format of the agent's final answer (the plan):**
  `.factory/explore/plan-schema.json`
- **Skill it is told to use:** `pr`, for the style of its comments
- **Time limit:** 45 minutes for the agent's part

What all agents have in common is described in [README.md](./README.md).

## How to start it

Add the label **`agent:explore`** to an **issue**.

- One run explores **every** open issue labelled `agent:explore`, together,
  not only the one you just labelled. So you can label several issues and get
  one run, which also spots duplicates among them.
- If a run is already going, the new one waits and then takes whatever was
  labelled in the meantime. Runs are never stopped halfway.
- To try again, add `agent:explore` again.

The label must exist first, and no workflow can create the label that starts
it. Create it once with the setup script (see
[Setting up the labels](./README.md#setting-up-the-labels)):

```powershell
./.github/setup-labels.ps1
```

## What the agent reads

- Every issue in the batch: its title, its description, and the comments
  written by people with write access. The workflow's own status comments
  are left out.
- `CLAUDE.md`, `docs/GLOSSARY.md`, `CODING_STANDARDS.md` and the decision
  records in `docs/adr/`.
- The code the issues would touch.

## What happens during a run

The run has three parts ("jobs"). Only the first one runs the agent, and that
one has no key that can change anything on GitHub.

```mermaid
flowchart TD
    L["A person adds agent:explore"] --> B["List the batch: every open issue with agent:explore.<br/>Each one: agent:explore off, agent:in-progress on"]
    B --> S["Machine prepared: code downloaded,<br/>.NET 10 installed, app built once,<br/>Claude Code installed"]
    S --> A["The agent explores<br/>(step: Explore)"]
    A --> C{"Apply: is the plan<br/>acceptable?"}
    C -- no --> F["Nothing is written"]
    C -- yes --> P["For each issue: comment posted, then"]
    P --> D{"Its tag"}
    D -- duplicate --> CL["Closed as a duplicate"]
    D -- easy-call --> IM["agent:implement added:<br/>the implementer starts"]
    D -- "needs-a-human or blocked" --> NH["needs-a-human added"]
    F --> BL["Finish: agent:blocked on every issue<br/>still in progress"]
    A -. "agent failed" .-> BL
    CL --> E["Finish: agent:in-progress removed"]
    IM --> E
    NH --> E
    BL --> E
```

While the agent works, it:

1. reads every issue and groups the ones that look like the same problem;
2. explores each group with a helper agent (a subagent), in parallel. It
   checks the issue's claims against the code, names files and lines, and
   where it can, proves a claim with a throwaway test that it runs and then
   deletes;
3. marks duplicates: an issue that is the same as an older one points at the
   oldest, which survives;
4. gives each issue a tag:
   - `easy-call`: the change is clear and nobody would disagree with it;
   - `needs-a-human`: a person has to decide something first, or the issue's
     claims did not hold up;
   - `blocked`: it is waiting on something outside the repository, or on
     the person who reported it;
5. ends with the plan: one entry per issue, with its tag, the duplicate it
   points at (if any), and the comment to post. The plan must follow
   `plan-schema.json`. `run-agent.cs` saves it as `plan.json`.

The **apply** part checks the plan before it writes anything: every issue in
the batch exactly once, only known tags, no empty comment, and every
duplicate pointing at an issue that survives. If any rule fails, it writes
nothing at all.

## What you get back

**On each issue:**

- **A comment** with the findings: the tag and why, whether the issue's
  claims hold up (with files, lines and test results), which parts of the
  app it touches, whether the change could be undone easily, and the open
  questions a person has to answer. A duplicate gets one line saying why. The
  comment ends with what happens next and a link to the run's log.
- **The next label:**

  | Tag | What happens |
  | --- | --- |
  | a duplicate | the issue is closed as a duplicate of the oldest one |
  | `easy-call` | `agent:implement` is added, which starts the implementer straight away |
  | `needs-a-human`, `blocked` | `needs-a-human` is added. Answer the open questions, then add `agent:implement` yourself |

The implementer reads the explorer's comment before it opens any code.

**If the run fails, or the plan is refused:**

Every issue that hasn't moved on gets `agent:blocked` and a comment linking to
the log: "Re-add `agent:explore` to retry".

## How the labels on an issue change

```mermaid
stateDiagram-v2
    [*] --> explore: a person adds agent:explore
    explore --> in_progress: the run lists the batch
    in_progress --> implement: easy-call
    in_progress --> needs_a_human: needs-a-human or blocked
    in_progress --> closed: a duplicate
    in_progress --> blocked: the run failed
    blocked --> explore: a person adds agent:explore again
    needs_a_human --> implement: a person adds agent:implement
    implement --> [*]: the implementer starts
    closed --> [*]
```

## What it costs

The agent's part runs on a Windows machine, because the tests only run on
Windows. In a private repository, Windows minutes count double. Every
`easy-call` also starts an implementer run without anybody asking. The apply
and finish parts run nothing from the repository, so they use cheaper Linux
machines.

## Watching a run and reading the log

- While it runs, the issues have `agent:in-progress`. On the **Actions** tab,
  the workflow is called **Agent — Explore The Tickets**.
- The step **List the batch** (explore job) shows which issues the run took.
- The step **Explore** has the agent's own log.
- The step **Check the plan** (apply job) says why a plan was refused, or
  lists each issue with its tag.

```powershell
gh run list --workflow agent-explore.yml
```

## Files

| File | What it is for |
| --- | --- |
| `.github/workflows/agent-explore.yml` | The workflow: listing the batch, running the agent, checking the plan, comments, labels, closing duplicates. |
| `.factory/explore/prompt.md` | The agent's instructions. |
| `.factory/explore/plan-schema.json` | The format of the agent's plan. |
| `.factory/run-agent.cs` | Starts Claude Code, writes the log, and saves the plan. |
| `.claude/skills/pr/` | The skill whose style the comments follow. |
