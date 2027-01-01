import type { Rival } from '../mobs.ts'

export const LORWYN: Rival[] = [
  { look: 'goldmeadowHarrier', name: 'Goldmeadow Harrier', home: [0], strength: 2, pace: [1.0, 1.14], life: [10, 15], poise: 0.1, girth: [0.5, 0.45, 2.3] },
  { look: 'mulldrifter', name: 'Mulldrifter', home: [1], strength: 4, pace: [0.94, 1.08], life: [16, 24], poise: 0.2, jumps: true, girth: [0.75, 1.2, 2.2] },
  { look: 'shriekmaw', name: 'Shriekmaw', home: [2], strength: 3, pace: [0.9, 1.06], life: [20, 30], poise: 0.5, girth: [1.6, 1.6, 3.2] },
  { look: 'ashlingThePilgrim', name: 'Ashling the Pilgrim', home: [3], strength: 4, pace: [1.06, 1.18], life: [15, 23], poise: 0.2, jumps: true, wind: 12, girth: [0.5, 0.6, 2.6] },
  { look: 'doran', name: 'Doran, the Siege Tower', home: [0, 2, 4], strength: 5, pace: [0.56, 0.74], life: [32, 40], poise: 0.9, girth: [1.2, 0.95, 3.6] },
]
