import type { Rival } from '../mobs.ts'

export const SHADOWMOOR: Rival[] = [
  { look: 'kitchenFinks', name: 'Kitchen Finks', home: [0, 4], strength: 4, pace: [0.98, 1.14], life: [12, 20], poise: 0.15, girth: [1.1, 1.1, 2] },
  { look: 'oona', name: 'Oona, Queen of the Fae', home: [1, 2], strength: 5, pace: [0.72, 0.9], life: [24, 34], poise: 0.5, jumps: true, girth: [1.1, 1, 3.3] },
  { look: 'demigodOfRevenge', name: 'Demigod of Revenge', home: [2, 3], strength: 5, pace: [1.0, 1.16], life: [26, 36], poise: 0.6, jumps: true, girth: [0.95, 0.9, 3.1] },
  { look: 'reaperKing', name: 'Reaper King', home: [8], strength: 3, pace: [0.62, 0.82], life: [30, 40], poise: 0.65, girth: [1.25, 1.3, 3.2] },
  { look: 'swansOfBrynArgoll', name: 'Swans of Bryn Argoll', home: [0, 1], strength: 4, pace: [1.0, 1.14], life: [18, 28], poise: 0.25, jumps: true, girth: [0.8, 1, 2.5] },
]
