import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The overworld demos need no server of their own: everything runs in the browser. Port 5391 keeps clear of the duel
// server (5380), its dev client (5381) and the installed duel service (5385).
export default defineConfig({
  plugins: [react()],
  server: { port: 5391, strictPort: true },
  build: { chunkSizeWarningLimit: 1500 },
})
