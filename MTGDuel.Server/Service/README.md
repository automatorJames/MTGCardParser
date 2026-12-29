# The duel server as a service

A Release build running as a Windows service and serving **http://localhost:5385**, published again after every
change, so a browser window left open on it picks each change up by itself.

| | |
| --- | --- |
| App | `C:\MTGDuel\app\` (the client built into `wwwroot`, then a `dotnet publish -c Release`) |
| Service | `MTGDuel`, running as you, starting with Windows |
| Data | `%LOCALAPPDATA%\MTGDuel\`: games, decks, reports, art, the assistant's folders, the same as a debugging session's; and the matches in progress, in `matches-service` (a debugging session's are in `matches`) |
| Settings | `appsettings.json` as in the project, plus `appsettings.Production.json`, which `publish.ps1` writes: the repository's `decks` folder, the source root the assistant reads, and the commit published (game logs record it). Only `--urls` is on the service's command line |
| Network | localhost, and the local network once `open-to-network.ps1` has run: firewall rule *MTG Duel (local network)*, TCP 5385, from the local subnet only. The debug assistant, playtest runs and `/mcp` drive agents as you, so they answer this computer only (`HereOnly.cs`) |
| Log | the Application event log, source `MTGDuel.Server` |

It runs as your account rather than a service account: it reads the rules from your forge-study folder, keeps its
data in your profile, and the debug assistant uses your Claude sign-in (`%USERPROFILE%\.claude`). If that sign-in
expires, run `claude auth login`; the service picks it up on its next request.

## Set up (once)

```powershell
.\MTGDuel.Server\Service\publish.ps1            # build to C:\MTGDuel\app
.\MTGDuel.Server\Service\install-service.ps1    # elevated: asks for your Windows password, installs and starts it
```

The install gives your account the right to log on as a service and lets it start and stop `MTGDuel` without
elevation (so an agent can publish). A change of your Windows password needs the service's changed too (Services,
MTGDuel, Log On; or uninstall and install again).

## Open it to the local network (once)

```powershell
.\MTGDuel.Server\Service\open-to-network.ps1 -AllowOnPublicNetwork    # elevated; -Close undoes it
```

Then every machine on the local network can play, build decks and watch replays at **http://&lt;this computer&gt;:5385**,
with the same decks and saved games. There is no sign-in: anyone on the network can change or delete them. Without
`-AllowOnPublicNetwork` the rule applies only where Windows calls the network Private (or Domain), and the script
says so if yours is Public. A publish keeps it open.

## Publish a change

```powershell
.\MTGDuel.Server\Service\publish.ps1    # build, stop if running, copy in, start again if it was running
```

It builds everything (the client, then a Release publish to `C:\MTGDuel\stage`) before it stops anything: a build that
fails leaves the server running, and one that works keeps it down only for the copy into `app\` and its start (the
rules load before it serves, a few seconds). It says which commit it's serving and how long the start took.

An open page asks `/api/build` every two seconds while it's visible, and reloads itself when the server comes back as
another build (a debugging session's restart does the same).

**Matches resume.** Each match in progress is saved as it goes (`%LOCALAPPDATA%\MTGDuel\matches-service\<id>.json`:
its setup and seed, the decks after sideboarding, the games finished, the log of the one being played). At startup the
server takes each up again: the game in progress is dealt again from its seed and its log's answers are given again,
then it waits on the decision it was waiting on, and the reloaded page is back in the game. A publish usually changes
the engine, so each answer is checked against what the engine asks now; at the first that no longer fits, the game goes
on from there, played afresh, and the log says how far the replay got. A match not played on for a day is forgotten.
A debugging session keeps its own in `matches`, so the two never take up each other's.

## Day to day

- `Start-Service MTGDuel` / `Stop-Service MTGDuel` (no elevation), or Services. A publish puts it back as it found it:
  running if it was, stopped if not.
- A debugging session in Visual Studio serves http://localhost:5380 from the project, beside the service; both use
  the same data folder.
- Uninstall: `uninstall-service.ps1` (elevated), then delete `C:\MTGDuel` if you're done with it. Your data in
  `%LOCALAPPDATA%\MTGDuel` stays.
