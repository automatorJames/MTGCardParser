import type { Rival } from '../mobs.ts'

export const ALLIANCES: Rival[] = [
  { look: 'phelddagrif', name: 'Phelddagrif', home: [0, 1, 4], strength: 4, pace: [0.84, 1.02], life: [22, 32], poise: 0.6, jumps: true, girth: [0.75, 1.2, 2.2] },
  { look: 'stormCrow', name: 'Storm Crow', home: [1], strength: 3, pace: [1.04, 1.18], life: [10, 18], poise: 0, jumps: true, girth: [0.7, 0.7, 2.2] },
  { look: 'lordOfTresserhorn', name: 'Lord of Tresserhorn', home: [2], strength: 4, pace: [0.68, 0.86], life: [28, 38], poise: 0.6, girth: [0.7, 0.5, 2.6] },
  { look: 'balduvianHorde', name: 'Balduvian Horde', home: [3], strength: 5, pace: [0.98, 1.12], life: [22, 32], poise: 0.45, girth: [1.05, 1.1, 2.1] },
  { look: 'gargantuanGorilla', name: 'Gargantuan Gorilla', home: [4], strength: 3, pace: [0.62, 0.82], life: [32, 40], poise: 0.8, girth: [1.15, 1.15, 2.9] },
]
