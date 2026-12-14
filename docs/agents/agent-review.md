# The reviewer: checking a pull request

The reviewer reads a pull request as a stranger would. It checks two things:
does the code follow the project's rules, and does it do what the issue asked
for? It fixes the problems it can, writes a review comment, and leaves notes
on the lines it couldn't fix. Then it marks the pull request "ready for
review". When the review passed and the change is safe to undo and limited
in reach, the workflow also merges it, with nobody asked (see
[When it merges on its own](#when-it-merges-on-its-own)). Otherwise a person
reads it and decides whether to merge.

- **Workflow file:** `.github/workflows/agent-review.yml`
- **Instructions:** `.factory/review/prompt.md`
- **Format of the agent's final answer:** `.factory/review/review-schema.json`
- **Helper program:** `.factory/review/build-review.cs` turns that answer into
  notes on lines of code on GitHub
- **Skill it is told to use:** `code-review`
- **Time limit:** 30 minutes

What all agents have in common is described in [README.md](./README.md).

## How to start it

The implementer adds the label **`agent:review`** to every pull request it
opens, so the reviewer starts on its own. You can also add it yourself to a
**pull request**: to review again, when the implementer's hand-off failed, or
on any pull request from a branch in this repository, not only on ones the
implementer made.

- If the pull request already has a review going, the new one waits.
  Reviews are never stopped halfway, because the fixes they made would be
  lost.
- To try again, add `agent:review` again.
- It can't review a pull request from a fork, meaning someone else's copy of
  the repository. Such a run doesn't get the secret keys and fails straight
  away. That is on purpose: letting a stranger's code run next to keys that
  can change the repository would be unsafe.

## What the agent reads

The reviewer knows nothing about how the pull request was made. It doesn't see
the implementer's notes or reasoning. It starts from scratch with three
things:

1. **The changes** in the pull request, compared with the branch it will merge
   into.
2. **The project's rules:** `CODING_STANDARDS.md`, plus `CLAUDE.md`,
   `docs/GLOSSARY.md` and the decision records in `docs/adr/`.
3. **The issue** the pull request is meant to solve. The workflow finds it
   from "Closes #N", "Fixes #N" or "Resolves #N" in the pull request
   description, and saves it as `review-spec.md`. If there is none, the
   reviewer can only check the rules, and it says so.

Starting from scratch is the point. A reviewer that never saw the
implementer's reasoning can't be talked into the same mistakes.

## What happens during a run

```mermaid
flowchart TD
    L["A person adds agent:review"] --> T["Labels: agent:review and agent:blocked removed,<br/>agent:in-progress added"]
    T --> S["Machine prepared: the pull request's code downloaded,<br/>the issue saved, .NET 10 installed,<br/>app built once, Claude Code installed"]
    S --> B["On the pull request's branch;<br/>commit check switched on"]
    B --> A["The agent reviews<br/>(step: Review the pull request)"]
    A --> BR["Notes on lines outside the changes<br/>are removed"]
    BR --> PU{"Did the agent<br/>commit fixes?"}
    PU -- no --> V
    PU -- yes --> PB{"Did the push to the<br/>pull request's branch work?"}
    PB -- yes --> V["Review comment posted"]
    PB -- "no: someone else pushed meanwhile" --> FB["Fixes pushed to a new branch,<br/>with its own draft pull request"]
    FB --> V
    V --> IC["Notes posted on the lines of code"]
    IC --> RD{"Did the agent write<br/>a real review?"}
    RD -- yes --> RE["Pull request marked ready for review"]
    RD -- no --> KD["Pull request stays a draft"]
    RE --> MR{"Do all the merge rules hold?<br/>(not after a refused push)"}
    MR -- yes --> MG["Merged, and a comment says so"]
    MR -- no --> NM["Comment: not merged, and why"]
    MG --> E["Label agent:in-progress removed"]
    NM --> E
    KD --> E
    FB -.-> BL["Label agent:blocked added"]
    A -. "agent failed" .-> BL
```

While the agent works, it:

1. reviews the changes with the `code-review` skill, in two parts:
   **Standards** (does it follow the rules?) and **Spec** (does it do what the
   issue asked?)
2. fixes every problem it can, each as a commit on the pull request's branch.
   Each commit goes through the commit check (format, build, tests).
3. writes its review to the file `review-verdict.md`, in this layout:

   ```text
   ## Standards: PASS | CHANGES REQUESTED
   ## Spec: PASS | CHANGES REQUESTED
   ## Rules this review wanted and could not find
   ## Merge danger
   ```

   For each problem, it says whether it fixed it (and in which commit) or left
   it (and on which file and line), and which rule it breaks. Under
   **Merge danger** it gives the change's **door** and **blast radius** (see
   below), each with a reason.
4. ends with an answer in a fixed format (`review-schema.json`), which
   `run-agent.cs` saves as `review-answer.json`. It holds the same calls as
   the review comment (`standards`, `spec`, `door`, `blast_radius`,
   `missing_rules`), and the problems it did not fix, each with its file,
   line and explanation.

## What you get back

**On the pull request:**

- **Fixes**, as commits on the pull request's branch. They are added on top,
  never overwriting anyone's work.
- **A review comment** with both results (Standards and Spec) and the problems
  found. It ends with a note that the reviewer only saw the changes, the rules
  and the issue.
- **Notes on lines of code**, one for each problem it didn't fix, on the file
  and line where it is. GitHub refuses all the notes if even one is on a line
  the pull request didn't change. So `build-review.cs` removes those first and
  writes "Dropping the comment on …" in the log.
- **The pull request marked "ready for review"**, whether the review passed or
  not, because someone has now read it. If the agent broke and wrote no
  review, the pull request stays a draft.

## When it merges on its own

After the pull request is marked ready, the workflow decides whether to merge
it. It reads the agent's answer, not its prose, and merges only when **all**
of these hold:

| Rule | Must be |
| --- | --- |
| Standards | `PASS` |
| Spec | `PASS`. A pull request that closes no issue is `NO SPEC`, and is not merged |
| Door | `two-way`: undoing the merge undoes the change completely |
| Blast radius | `small` or `medium`, not `large` |
| Rules this review wanted and could not find | none |

The review comment's own `## Standards:` and `## Spec:` headings must say
`PASS` as well, so the answer and the comment can't disagree.

What the agent counts as what:

- **Door.** Two-way: reverting the merge undoes everything. One-way:
  something outlives a revert, such as a change to the saved note files'
  format, files written to the user's disk, or a setting.
- **Blast radius.** Small: one area under `ePostIt/` (such as `Notes/`,
  `Alarms/` or `Tray/`) and its tests. Medium: several areas, or code they
  share. Large: the saved note files, startup, anything that touches every
  note at once, or `.github/`, `.factory/`, `.githooks/` or the build.
- When the agent is unsure, it must pick one-way and the larger radius.

The merge uses a merge commit, and it is pinned to the exact commit that was
reviewed: if anyone pushed after the review, GitHub refuses it. A merge of a
pull request that says "Closes #N" also closes the issue.

Either way, the pull request gets a comment: **Merged automatically**, with
the door and blast radius, or **Not merged automatically**, with every rule
that stopped it. If all the rules held but GitHub refused the merge, the
comment says so, and the pull request stays open and ready for a person.

Nothing is merged when the agent failed, when its push was refused (below),
or when any step before the merge failed.

**If someone pushed to the branch while the review was running:**

The reviewer's push is refused, so nobody's work is overwritten. Its fixes go
to a new branch, `<branch name>-<run number>`, with its own draft pull request.
The notes on the lines go there too. The original pull request gets
`agent:blocked`, and the review comment explains it: keep one of the two pull
requests and close the other.

**If the agent fails:**

The comment says the run produced no review, links to the log, and says
"Re-add `agent:review` to retry". The pull request gets `agent:blocked` and
stays a draft.

## How the labels on the pull request change

```mermaid
stateDiagram-v2
    [*] --> review: a person adds agent:review
    review --> in_progress: the run starts
    in_progress --> ready: a review was posted
    ready --> merged: every merge rule holds
    in_progress --> blocked: the agent failed, or its push was refused
    blocked --> review: a person adds agent:review again
    ready --> [*]
    merged --> [*]
    note right of ready: no agent label; the pull request is ready for review, and a comment says why it was not merged
```

## Watching a run and reading the log

- While it runs, the pull request has `agent:in-progress`. On the **Actions**
  tab, the workflow is called **Agent — Review A Pull Request**. The run also
  shows in the pull request's list of checks.
- The step **Review the pull request** has the agent's own log.
- The step **Collect the three primary sources** shows exactly which issue the
  agent was given. "No spec available" there means the pull request
  description doesn't say which issue it closes.
- The step **Build the inline review** says how many notes on lines it kept,
  and which ones it removed.
- The step **Merge when every rule allows it** prints what stopped a merge,
  or merges.
- The step **Push the review's fixes** lists the reviewer's commits. It says
  "Nothing to push" if there were none, and warns if the push was refused.

```powershell
gh run list --workflow agent-review.yml
```

## An example

Pull request #5, "Add pink to the palette", which the implementer made from
issue #4:

| | |
| --- | --- |
| Time from label to "ready for review" | 4 min 14 s, of which the agent worked 2 min 28 s |
| The agent's work | Claude Opus, 28 turns, 132 s, cost $1.26 |
| Review result | Standards: PASS. It fixed two problems in one commit and left the rest as judgement calls. |
| What it left on the pull request | one fix commit, a review comment, 2 notes on lines of code, and the pull request marked ready |

## Files

| File | What it is for |
| --- | --- |
| `.github/workflows/agent-review.yml` | The workflow: labels, collecting the issue, running the agent, pushing the fixes (or the new branch), the review comment, the notes on lines, marking ready, and the merge rules. |
| `.factory/review/prompt.md` | The agent's instructions, including what door and blast radius mean. |
| `.factory/review/review-schema.json` | The format of the agent's answer: its calls, which the merge rules read, and its unfixed problems. |
| `.factory/review/build-review.cs` | Turns that list into notes on lines of code, and removes notes on lines the pull request didn't change. |
| `.factory/run-agent.cs` | Starts Claude Code, writes the log, and saves the agent's final list. |
| `.claude/skills/code-review/` | The skill the instructions name. |
| `.githooks/pre-commit` | The commit check: format, build and tests. |
