import type { Rival } from '../mobs.ts'

export const FUTURESIGHT: Rival[] = [
  { look: 'tarmogoyf', name: 'Tarmogoyf', home: [4], strength: 3, pace: [0.72, 0.92], life: [26, 38], poise: 0.6, girth: [1.2, 1.35, 3] },
  { look: 'magusOfTheMoon', name: 'Magus of the Moon', home: [3], strength: 4, pace: [0.92, 1.08], life: [16, 26], poise: 0.15, girth: [0.7, 0.6, 2.6] },
  { look: 'korlash', name: 'Korlash, Heir to Blackblade', home: [2], strength: 5, pace: [0.66, 0.86], life: [28, 40], poise: 0.7, girth: [0.95, 0.65, 2.7] },
  { look: 'venser', name: 'Venser, Shaper Savant', home: [1], strength: 4, pace: [0.98, 1.14], life: [16, 26], poise: 0.1, jumps: true, girth: [0.6, 0.55, 2.4] },
  { look: 'oriss', name: 'Oriss, Samite Guardian', home: [0], strength: 2, pace: [0.94, 1.08], life: [18, 28], poise: 0.15, girth: [0.55, 0.45, 2.4] },
]
