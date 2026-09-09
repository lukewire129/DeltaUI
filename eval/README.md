# Nuri Agent Eval

Automated evaluation of how reliably coding agents build Nuri applications from single prompts. No manual scoring: the judges are the compiler and the OS process manager, and stronger judges plug in as they ship.

Two conditions are measured:

- **NuGet mode** (default): the agent gets a scaffolded app from the dotnet new templates, with (`skill`) or without (`-NoSkill`) the Nuri skill injected into the workspace.
- **Repo mode** (`-FromRepo`): the agent gets a clone of this repository and the request "build X based on this repository" — the zero-install handoff scenario. It must discover application mode through `AGENTS.md`, the bootstrap skills, and `apps/README.md` on its own. Condition label: `repo`. Repo mode reads committed HEAD, so commit before running; `-NoSkill` does not apply (the bootstrap is part of the repository).

## Run

```powershell
pwsh eval/run-eval.ps1 -Agent claude                 # full set, skill installed
pwsh eval/run-eval.ps1 -Agent opencode -NoSkill      # control condition
pwsh eval/run-eval.ps1 -Agent claude -FromRepo       # repo-handoff scenario
pwsh eval/run-eval.ps1 -Ids 1,2 -NuriVersion 0.4.0   # subset, newer packages
pwsh eval/run-eval.ps1 -SkipAgent -Ids 1,5 -RunSeconds 3        # plumbing self-test on templates
pwsh eval/run-eval.ps1 -FromRepo -SkipAgent -Ids 1 -RunSeconds 3  # plumbing self-test on the HelloNuri seed
```

Requirements: `dotnet` SDK, the selected agent CLI on PATH (`claude`, `opencode`, or `codex`), `git` for repo mode, and a desktop session for the run gate (WPF/Avalonia exes launch real windows; the runner closes them after `-RunSeconds`). Missing `Nuri.Templates` are packed from source and installed automatically in NuGet mode.

## Pipeline

For each prompt in `prompts.json`:

1. **Workspace**: scaffold with `dotnet new nuri.wpf` / `nuri.avalonia` (pinned via `--nuriVersion`), or `git clone` the repository (repo mode).
2. **Skill condition**: in NuGet mode, unless `-NoSkill`, copy `skills/nuri/` into the workspace (`.claude/skills/nuri` and `.agents/skills/nuri`) so the agent auto-discovers it. In repo mode the clone carries the bootstrap skills natively.
3. **Agent**: one headless invocation with a constant preamble plus the prompt. No hints, no corrections. Timeout: `-AgentTimeoutMinutes`.
4. **Build gate**: `dotnet build -c Release` exit code (repo mode: every new `apps/*` project; falls back to the `apps/HelloNuri` seed when nothing new exists, and records `no new app project` in that case).
5. **Run gate**: the produced exe must stay alive for `-RunSeconds` (catches startup crashes, unhandled UI-thread exceptions).
6. **Record**: append to `results.csv` (`date,agent,skill,promptId,template,agentExit,build,run,notes`) and keep the full workspace (agent log, build log, generated source) for inspection.

## Judge Roadmap

| Judge | Status | Automates |
|---|---|---|
| Compiler (build gate) | shipped | syntax, API misuse, package drift |
| Process liveness (run gate) | shipped | startup crashes, threading violations |
| Diagnostics dump | Phase 2A | `DuplicateKey`, `Unsupported*`, `FullRebuild` spam, patch counts, without a human opening DevTools |
| Headless snapshot | Phase 2C | visual verification and CI visual regression |
| MCP interaction | Phase 2B | behavior gates (click, type, assert UI state) driven by the agent or the runner |

Until the diagnostics judge ships, `prompts.json` carries a `manualChecks` note per prompt for occasional human spot-checks of behavior and identity preservation.

## Feedback Loop

Every failed run is a classification, not a shrug:

1. **Skill/documentation gap** - fix `skills/nuri/SKILL.md`, `skills/nuri/references/*`, or `docs/guides/*` (with `docs/ko/*` mirrors), then re-run the failed prompt.
2. **Library gap** - route to the samples roadmap in `samples/README.md`.
3. **Agent limitation** - record agent/model in `results.csv`; compare across agents.

Run the suite after releases and after skill changes; the diff between skill and no-skill conditions is the published evidence for the agent-native positioning.
