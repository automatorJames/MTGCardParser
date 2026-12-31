# Agents: start here

This repository holds several projects (a generic parsing engine and its Magic: The Gathering grammar, a rules IR and its lowering, a rules engine, computer opponents, a browser duel service) and several streams of work on them. Different AI agents and harnesses pick these up in turn. This file maps each workstream to the document that runs it, and lists the rules that hold for all of them. Read the one document for the workstream you're asked to continue; you don't need the others.

## Workstreams

| Workstream | Start with | Notes |
|---|---|---|
| **Overall plan (start here)** | `NEXT-STEPS.md` | The phases after coverage, in order: validate the IR, trim the overrides, playtest, train a bot. |
| Coverage loop (paused: every card in scope plays) | `COVERAGE-LOOP.md` | Making every card executable except the excluded ones (Commander/multiplayer rules, the 17 pinned exceptions). The whole manual: goal, state, exclusions, tools in `tools/coverage/`, fix ladder, per-unit steps, parallel waves. |
| **Every card proved in play** (under way since 31 December 2026) | `CARD-VALIDATION.md` | Agents play every card and leave a test for every distinct ability in `MTGEngine.CardTests`; the ledger in `tools/validate/ledger` says which cards are shown to work. |
| **Playtest/bugfix loop** (paused at round 1046) | `PLAYTEST-LOOP.md` | Agents play games against the bot and file bug reports; each batch is fixed as an engine round. The file is the whole manual: current state, steps, rules, open items. Backlog in `SWEEP-BACKLOG.md`, history in `ROUND-HISTORY.md`. |
| Grammar (Glyphotype, MTGGlyphs) | `.claude/skills/grammar/SKILL.md` | Runs through the glyphotype MCP server (the DocumentAnalysisInterface app). Model guidance in `AGENT-MODEL-EVALUATION.md`; speed in `PERFORMANCE-PLAN.md` and `PERFORMANCE-REVIEW.md`. |
| Rules IR and engine architecture | `HANDOFF.md` (its first sections) | The three layers, their projects and metrics. Long: read the top, not the whole file. |
| Computer opponent | `BOT-SUMMARY.md`, then `BOT-HANDOFF.md` | `SEARCH.md`, `EVALUATION.md`, `LOOKAHEAD.md` and `BOT-ROADMAP.md` for detail; `BOT-MODEL.md` for the learned bot, in training since 24 December 2026 (its section "Training under way" is the current state). |
| Duel GUI and service | `DUEL-GUI.md` | The browser duel screen and the local service it runs on. |
| Overworld (the RPG) | `MTGWorld.Client/README.md`, then `MTGWorld.Client/ROADMAP.md` | On master like the rest since 2026-12-29 (the `overworld` branch is retired). Its duels are the duel client and server themselves. The README says what the game is and what is decided; the roadmap has the units to build next. |

## Rules for every workstream

- **Git:** commit straight to master, one unwrapped paragraph per commit message, and push. Then publish what the change is part of: the duel service (`MTGDuel.Server/Service/publish.ps1`), the overworld (`MTGWorld.Server/Service/publish.ps1`), or both where they share it (the engine, the bots, `MTGDuel.*`). Never commit `.agents/`, `.codex/`, `MTGBotWorker/Properties/` or a stray `ProbeTests.cs`, and never leave anything staged.
- **Secrets:** never read or print `%LOCALAPPDATA%\ClaudeHarness\appsettings.Local.json` (an API key).
- **Leave alone:** the user's decks in `%LocalAppData%/MTGDuel/decks`, the user's in-progress duel matches, port 5380 (the user's Visual Studio debug server), and any process you didn't start.
- **Glyphotype stays corpus-generic:** no MTG references in the parsing engine or its tooling, comments and examples included.
- **Forge** (`C:/Users/James/source/forge-study`) is a design reference only. Don't couple code or data to it or translate its scripts. Its `lower-r15` folder holds this repository's own corpus outputs.
- **Windows:** the commands in these docs are for Git Bash. Python is `C:/Users/James/AppData/Local/Programs/Python/Python312/python.exe -I -X utf8`. Source files use CRLF: edit with `newline=''`, assert the old text occurs exactly once, and keep CRLF. Run `dotnet` commands one at a time.
- **Big files:** `HANDOFF.md` and `ROUND-HISTORY.md` are hundreds of kilobytes. Read the part you need (the top of one, the end of the other), never all of either.
