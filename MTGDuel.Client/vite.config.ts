import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The duel server (MTGDuel.Server, http://localhost:5380) owns the game, the decks, the art and the logs; the dev
// server proxies to it. `npm run build` writes the client into the server's wwwroot, which it serves.
const server = 'http://localhost:5380'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5381,
    proxy: {
      '/api': server,
      '/assets': server,
      '/hubs': { target: server, ws: true },
    },
  },
  build: {
    outDir: '../MTGDuel.Server/wwwroot',
    // Not /assets: the server serves the card art there.
    assetsDir: 'app',
    emptyOutDir: true,
  },
})
