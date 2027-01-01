import type { Rival } from '../mobs.ts'

export const TURTLES: Rival[] = [
  { look: 'triceratonCommander', name: 'Triceraton Commander', home: [0], strength: 5, pace: [0.82, 1], life: [26, 36], poise: 0.7, jumps: true, girth: [1, 0.8, 3.3] },
  { look: 'transdimensionalBovine', name: 'Transdimensional Bovine', home: [4], strength: 5, pace: [0.68, 0.88], life: [24, 34], poise: 0.5, jumps: true, girth: [0.9, 1, 2.9] },
  { look: 'dreamBeavers', name: 'Dream Beavers', home: [2], strength: 5, pace: [0.98, 1.14], life: [16, 26], poise: 0.15, jumps: true, girth: [0.85, 0.85, 2.9] },
  { look: 'utromScientists', name: 'Utrom Scientists', home: [1], strength: 4, pace: [0.86, 1.02], life: [14, 24], poise: 0.2, girth: [1.25, 1.1, 2.7] },
  { look: 'rockSoldiers', name: 'Rock Soldiers', home: [3], strength: 4, pace: [0.84, 1], life: [22, 32], poise: 0.65, girth: [1.05, 1.05, 2.7] },
]
