import { fileURLToPath } from 'node:url'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Walking the world needs no server. The cards do: the player's own, the shops and the pictures come from the game's
// server (MTGWorld.Server, http://localhost:5392). Port 5391 keeps clear of the duel server (5380), its dev client
// (5381) and the installed duel service (5385).
// Someone working on a copy of the game sets both apart (OVERWORLD_PORT, OVERWORLD_SERVER).
const server = process.env.OVERWORLD_SERVER ?? 'http://localhost:5392'

export default defineConfig({
  plugins: [react()],
  // The deck builder and the duel's screen are the duel client's own, used where they lie; they are to have the one React there is here.
  resolve: { alias: { '@duel': fileURLToPath(new URL('../MTGDuel.Client/src', import.meta.url)) }, dedupe: ['react', 'react-dom', '@microsoft/signalr'] },
  server: { port: Number(process.env.OVERWORLD_PORT) || 5391, strictPort: true, fs: { allow: ['.', '../MTGDuel.Client/src', '../MTGWorld.Server/Gear'] }, proxy: { '/api': server, '/assets': server, '/hubs': { target: server, ws: true } } },
  // Not into /assets, which is where the server has the pictures.
  build: { chunkSizeWarningLimit: 1500, assetsDir: 'app' },
})
