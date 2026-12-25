import type { Rival } from '../mobs.ts'

export const PROPHECY: Rival[] = [
  { look: 'glitteringLion', name: 'Glittering Lion', home: [0], strength: 4, pace: [1.0, 1.15], life: [18, 28], poise: 0.3, jumps: true, girth: [0.95, 1.05, 2.5] },
  { look: 'spiketailHatchling', name: 'Spiketail Hatchling', home: [1], strength: 3, pace: [1.05, 1.18], life: [10, 18], poise: 0, jumps: true, girth: [0.5, 0.6, 1.9] },
  { look: 'avatarOfWoe', name: 'Avatar of Woe', home: [2], strength: 5, pace: [0.88, 1.04], life: [30, 40], poise: 0.6, girth: [0.45, 0.4, 2.2] },
  { look: 'lesserGargadon', name: 'Lesser Gargadon', home: [3], strength: 4, pace: [0.62, 0.84], life: [30, 40], poise: 0.9, grip: 4, girth: [0.78, 1.15, 2.3] },
  { look: 'sporeFrog', name: 'Spore Frog', home: [4], strength: 2, pace: [0.92, 1.12], life: [10, 16], poise: 0.05, jumps: true, girth: [1, 0.95, 2] },
]
