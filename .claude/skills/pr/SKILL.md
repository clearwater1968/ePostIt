---
name: pr
description: "Use when writing a PR body."
metadata:
  credits:
    skill: show-me
    author: Dex Horthy
    organisation: Humanlayer
    url: "https://github.com/humanlayer/skills/blob/main/plugins/show-me/skills/show-me/SKILL.md"
---

Use this template for writing the PR body:

```markdown
## Summary

<diagram, diff-sketch, or tree>

## Evidence

- **Before:** <screenshot/output/failing test run>
  **After:** <screenshot/output/passing test run>

## Merge Danger

**Door:** <one-way or two-way>

<optional: description>

**Blast Radius:** <one-word description>

<optional: potential ramifications of merge>
```

## Sections

Skip all preambles and keep prose brief. Use the user's domain language from `docs/GLOSSARY.md` (or `GLOSSARY.md` at the repo root, if the project keeps it there).

### Summary

Pick the smallest view that makes the key point clear.

- Show logic or an algorithm as pseudocode:

```text
on(save)
  if content is unchanged
    return cached result
  write new content
  return fresh result
```

- Show runtime control flow as a call tree:

```text
submitForm
  createSession
    persistPrompt
    launchAgent
  navigateToSession
```

- Show UI structure as a component tree, including state and module boundaries that matter:

```text
<SessionPage> (apps/example/src/routes/session.tsx)
  useSessionEvents()
  <SessionToolbar>
    <RunSkillButton> (packages/ui)
```

- Show file responsibility or a broad refactor as a shallow file tree:

```text
src/
├── commands/       # parses user actions
├── sessions/       # owns session state
└── transport/      # sends API requests
```

- Show component interaction, control flow, or data flow with Mermaid:

```mermaid
sequenceDiagram
    participant User
    participant UI
    participant Daemon
    User->>UI: choose command
    UI->>Daemon: send expanded prompt
    Daemon-->>UI: stream result
```

- Use `diff` when the point is what changes and the surrounding shape already exists. Match the diff shape to the topic.

For a component change:

```diff
 <SessionPage>
   useSessionEvents()
   <SessionToolbar>
+    <RunSkillButton />
   <SessionTimeline>
+    <SkillResultCard />
```

For a file-layout change:

```diff
 src/
 ├── commands/
+│   └── show-me.ts       # expands the slash command
 ├── sessions/
-└── transport.ts
+└── transport/
+    ├── client.ts
+    └── stream.ts
```

For a call-tree or call-stack change:

```diff
 submitForm
   createSession
     persistPrompt
+    expandSkillMention
     launchAgent
-  navigateToSession
+  navigateToSession
+    subscribeToEvents
```

For a state or control-flow change:

```diff
 on(save)
-  write content
+  if content is unchanged
+    return cached result
+  write new content
+  invalidate cache
```

- Show the whole block when most of it is new, when omitted context would hide ownership or order, or when the user needs a copyable target shape:

```ts
function expandSkill(command: string): string {
  const skillName = command.slice(1);
  return `use the ${skillName} skill`;
}
```

#### Guidance

Place each visual next to the short text it supports. Keep only the calls, files, props, states, and boundaries needed to answer the user's current question or the options to resolve the current discussion point.

You may use one of these, you may use several, it is unlikely you will use all of them. Use your judgement and don't overwhelm the user.

### Evidence

Concrete evidence that the change works. Show a before and after.

Screenshots are S-tier. Whenever the change shows on screen (a window, a layout, a color, rendered output), take one: it lets the reader see the change working without checking out the branch. When you can only show it by running the app, do that; this is not limited to setups that are ready-made for screenshots.

- Run the PR's own build. A before-and-after pair comes from building the base branch too.
- Feed it sample data you create, never the user's real data. Check where a debug build reads and writes, and run a build that points somewhere disposable.
- Capture only the app: its windows or the region that changed, never the whole desktop, so nothing private ends up in the PR.
- Look at the image before you post it, and check it shows what the PR claims.
- Put it in the Evidence section as `![alt](./shot.png)` and pass the file with `--attach` to `gh pr create` or `gh pr edit`. `gh` uploads the file and points the reference at it. Paths are relative to the `--body-file`'s folder. Write alt text that states what the image proves.
- Stop any app you started.

When a screenshot is impossible (no desktop, nothing visible changes), say so in one line and fall back to execution evidence.

In ePostIt:

- A Debug build reads and saves the notes in `ePostIt/Data`, which are the user's own notes. Instead, build Release into a temporary folder: `dotnet build ePostIt/ePostIt.csproj -c Release -o <tmp>`. The build copies the user's notes into `<tmp>/Data`, so replace `<tmp>/Data/*.json` with sample notes. Then start `<tmp>/ePostIt.exe`; the notes show at startup.
- To capture the notes, find the app's visible windows by its process id and render each with the Win32 `PrintWindow` (flag 2) onto one image. The notes sit on one plain background, without the rest of the desktop.
- In the agent factory, save the PNGs in the `evidence` folder next to the `pr-body.md` your prompt names, and reference them as `./evidence/<name>.png`. The workflow attaches them when it opens the pull request.

Execution-based evidence is A-tier. Test results, console output. Show the exact test that now fails and passes, using pseudocode.

### Merge Danger

Describe whether it's a one-way or two-way door. You can walk back through two-way doors, but not one-way doors. A PR that is cheap to roll back is lower risk. Changes that involve destructive actions or hard-to-reverse decisions are one-way doors.

The blast radius is the potential impact or scope of the changes introduced by this PR. Consider all possibilities. Examples are layout shift, breakages for consumers, mobile responsiveness, etc.
