# MTG bot worker

A Windows service that plays bot-training games for a coordinating machine, so arenas run on several machines at once.
Only training uses it: the game itself never needs another machine.

## Install on a machine (once)

On the coordinating PC:

```powershell
.\MTGBotWorker\deploy-worker.ps1 -ComputerName OMEN -Package
```

This publishes the worker as one self-contained exe into `MTGBotWorker\bin\Publish\OMEN`. It also writes a
`settings.json` holding the machine's API key. Keys are kept in `%LocalAppData%\MTGBotWorker\keys.json`, which is also
how the arena finds its workers.

Copy that folder to the machine and run `install-service.ps1` from it in an elevated PowerShell. The script:
- installs the .NET 10 runtime if it's missing (jobs run framework-dependent builds of ConsoleUtility);
- registers the `MTGBotWorker` service (LocalService, automatic start, restarted on failure);
- opens TCP 8677 to the local subnet;
- checks the worker answers.

Jobs run at normal priority: below normal, Windows 11 treats them as background work and gives them a fraction of the cores. `-LowPriority` runs them below normal anyway.

Worker updates go out on their own. When the MTGBotWorker project's sources have changed, the next arena (`workers=1`)
or `ConsoleUtility workers` publishes the worker again into `%LocalAppData%\MTGBotWorker\current`. The arena then
pushes that build to each worker running another one, once the worker is idle: an update kills its jobs, which may be
another arena's. `ConsoleUtility workers` shows each worker's build, cores and jobs, and `workers update=1` updates the
idle ones straight away. `deploy-worker.ps1 -ComputerName OMEN`, without `-Package`, still pushes a build by hand. Bot
code needs no redeploy: it goes with each job.

## Use

```
ConsoleUtility arena rules.jsonl a=search,prune=1 b=search decks=premodern pairs=150 stop=1 parallel=8 workers=1
```

`workers=1` uses every machine in `keys.json`; `workers=path.json` uses a file of the same shape. This machine is one more box in the pool: it takes batches from the same queue and plays each in a child process, as a worker does (`parallel` games at once, half its cores by default); `parallel=0` leaves it out (it plays the rest itself if every box gives up). Games are handed out
in order, to this machine's threads and to the workers' batches alike. Each worker reports a game as it finishes, so
`stop=1` sees every machine's games. If a worker fails or stops answering, its unplayed games go back to the queue.
Each game is seeded on its own, so a game plays the same on any machine. Lines on stderr mark games played elsewhere
with "remotely". Once every game has started, a worker with nothing to do plays a game still running elsewhere as well
(one extra copy at most, longest-running first); the first result counts and the other copy is stopped, so a slow
machine doesn't hold up the end of a run. A machine that doesn't answer is tried again every two minutes, without
holding up the end either.

## Protocol

All `/api` calls need `Authorization: Bearer <key>`.

| Call | What |
|---|---|
| `GET /api/health` | `{version, machine, cores, slots, running, bundles}` |
| `GET /api/bundles/{hash}` | 204 if the bundle is here, 404 if not |
| `PUT /api/bundles/{hash}` | The bundle as a zip. ConsoleUtility's bundle holds its build in `app/`, `rules.jsonl`, `decks/` and any evaluation weights. It's named by the hash of its contents. |
| `POST /api/jobs` | `{bundle, exe, args, env}`. Runs `exe` (relative to the bundle) in the bundle's folder. Returns 202 `{id}`; 409 when every slot is busy; 404 with no such bundle. |
| `GET /api/jobs/{id}?from=N` | `{state, exitCode, output, next, error}`. `state` is running, done, failed or killed. `output` is stdout from byte `N`, in whole lines; `next` is where to read from next; `error` is the end of stderr. |
| `DELETE /api/jobs/{id}` | Kills the job and its children |
| `POST /api/admin/update` | A new worker exe as the body. Only the installed service with a key takes it; it restarts on the new build. |

Finished jobs are forgotten after a day. Bundles no job has used for `KeepBundlesDays` (7) are deleted.
