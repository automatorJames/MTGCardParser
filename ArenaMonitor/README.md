# Arena monitor

A Blazor app for watching bot training: the runs (arenas and evaluation fits) going now and done before, and the
machines playing them. It only reads; runs are still started from the command line (`ConsoleUtility arena …`).

```
dotnet run --project ArenaMonitor
```

Then open http://localhost:5290.

- **Overview:** the runs going now, each worker (answering, playing what, for which run, its build), and recent runs.
- **Run:** A's score; the decided games A won, with the 95% interval; the deck pairs one side took both games of, with
  the 99% interval the early stop watches; how the score moved as games finished. Also the configuration, every setting
  with its default filled in and explained; where each game was played; A's score by deck; what the workers did
  (batches, updates, failures); and every game.
- **Machines:** each worker's state, cores, build and recent jobs, each linked to its run.
- **Settings explained:** what each agent and setting means.
- **Notes:** the results log, roadmap, search design and hand-off notes from the repository, as they are now.

## Where it reads from

- **Runs:** `%LocalAppData%\MTGBotWorker\runs\<run>\`, written by the run itself (ConsoleUtility's `RunLog`):
  - `run.json`: the setup, with each agent's effective settings;
  - `events.jsonl`: games, worker events, the early stop and the end, one JSON object a line.

  A run is "Running" while its process is alive.
- **Workers:** the machines in `%LocalAppData%\MTGBotWorker\keys.json`, asked for `/api/health` and `/api/jobs` every
  five seconds.
- **Notes:** the repository holding `BOT-ROADMAP.md`, found above this project's folder.

`Monitor:Home` and `Monitor:Repository` in `appsettings.json` point it elsewhere.
