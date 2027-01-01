import type { Rival } from '../mobs.ts'

export const SCARS: Rival[] = [
  { look: 'wurmcoilEngine', name: 'Wurmcoil Engine', home: [8], strength: 3, pace: [0.66, 0.86], life: [32, 40], poise: 0.8, grip: 6, girth: [1.2, 1.4, 3] },
  { look: 'steelHellkite', name: 'Steel Hellkite', home: [8], strength: 2, pace: [0.94, 1.1], life: [28, 38], poise: 0.6, jumps: true, girth: [0.9, 1.3, 2.4] },
  { look: 'skithiryx', name: 'Skithiryx, the Blight Dragon', home: [2], strength: 4, pace: [0.92, 1.08], life: [26, 36], poise: 0.45, jumps: true, girth: [0.8, 1.1, 3.2] },
  { look: 'kuldothaPhoenix', name: 'Kuldotha Phoenix', home: [3], strength: 3, pace: [1.04, 1.18], life: [18, 28], poise: 0.15, jumps: true, girth: [0.8, 1, 2.6] },
  { look: 'ezuri', name: 'Ezuri, Renegade Leader', home: [4], strength: 4, pace: [1, 1.15], life: [18, 28], poise: 0.3, jumps: true, girth: [0.45, 0.42, 1.9] },
]
