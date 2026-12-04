# MTGDuel.Client

The duel screen, the match setup and the replay viewer (React + TypeScript + Vite). `src/duel/` is the reusable duel module; `src/app/` is this app's shell. See `DUEL-GUI.md` at the repo root for the design and how to run it.

- `npm run build`: build into `../MTGDuel.Server/wwwroot`, which the server serves on http://localhost:5380.
- `npm run dev`: dev server on http://localhost:5381, proxying to the duel server.
- `node scripts/cdp.mjs ...`: drive a Chrome started with `--remote-debugging-port=9333` (goto, eval, click, key, shot).
