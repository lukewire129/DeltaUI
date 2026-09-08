# Nuri Agent Eval Harness

This harness measures how reliably AI coding agents build correct Nuri applications on the first attempt, with and without the Nuri agent skill (`skills/nuri/`). The results drive skill and documentation fixes and serve as public evidence for the agent-native positioning.

## Why

Nuri is pure C# with no XAML, so agents can verify their own output with the compiler. This harness turns that advantage into a repeatable measurement: a failure is a skill gap, not an agent gap.

## Setup

For each run:

1. Create a fresh temp directory.
2. Install the templates: `dotnet new install Nuri.Templates` (or pack locally: `dotnet pack src/Nuri.Template -c Release -o artifacts/packages`).
3. Choose the condition: skill installed (`.claude/skills/nuri` or agent equivalent) or not installed.
4. Give the agent one prompt from the set below as a single message. No follow-up hints, no corrections.
5. Record the outcome, then reset the directory for the next run.

Pin and record: agent product and model, Nuri package version, skill condition, date.

## Prompt Set

| # | Prompt | Primary checks |
|---|---|---|
| 1 | Build a counter app with increment, decrement, and reset buttons (WPF). | build, run, basic hooks |
| 2 | Build a todo app: add, edit inline, remove, filter all/active/done, with a live count (WPF). | keyed list identity, controlled input |
| 3 | Build a settings page with text, checkbox, radio group, and toggle; validate and show errors; Save/Reset (WPF). | form state, validation pattern |
| 4 | Build a command palette: search input filters a keyed command list, Enter runs the selection (WPF). | keyboard events, filtering |
| 5 | Build a master-detail view: selectable list on the left, detail pane on the right, selection survives reorder (Avalonia). | selection state, Grid layout |
| 6 | Build a 3-tab app with a router; each tab keeps its own state when switching (WPF). | navigation, route-local state |
| 7 | Build a page that loads a list asynchronously with a loading indicator and an error state (WPF). | useEffect, cancellation/cleanup |
| 8 | Build a modal dialog over a main view; Escape closes; state resets on reopen (WPF). | mount/unmount, effect cleanup |
| 9 | Build a small dashboard with two animated cards (opacity or margin transitions) that interrupt cleanly on click (WPF). | transitions, interruption |
| 10 | Build a file-explorer-style tree with expand/collapse, rename, and delete (WPF). | recursive keyed components, lifecycle cleanup |

## Scoring

Score each run per prompt:

| Metric | Pass condition |
|---|---|
| Build | `dotnet build -c Release` exits 0 with no agent retry loops beyond self-correction from compiler errors |
| Run | app launches and the window shows the expected content |
| Behavior | all interactions in the prompt work manually |
| Identity | reorder/filter/edit do not reset or leak row state (prompts 2, 5, 10) |
| Diagnostics | no `DuplicateKey`, `UnsupportedProperty`, `UnsupportedEvent`, or per-interaction `FullRebuild` entries |
| Conventions | hooks unconditional and ordered, `.Key(...)` on dynamic children, no renderer types inside components |

Report: first-attempt pass rate per prompt and overall, skill vs no-skill, per agent/model. Patch count from diagnostics is recorded when relevant.

## Feedback Loop

For each failure:

1. Classify: skill gap, documentation gap, library gap, or agent limitation.
2. Skill/documentation gap: fix `skills/nuri/SKILL.md`, its `references/*.md`, or `docs/guides/*` (plus `docs/ko/*` mirrors for durable references).
3. Library gap: file it against the samples roadmap in `samples/README.md`.
4. Re-run the failed prompt to confirm the fix.

## Results Log

Record results as rows in `eval/results.csv` (create on first run):

```csv
date,agent,model,package-version,skill,prompt,build,run,behavior,identity,diagnostics,conventions,notes
```
