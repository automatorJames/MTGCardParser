import type { Rival } from '../mobs.ts'

export const SAVIORS: Rival[] = [
  { look: 'kataki', name: "Kataki, War's Wage", home: [0], strength: 5, pace: [0.95, 1.12], life: [18, 28], poise: 0.3, girth: [0.75, 0.6, 2.1] },
  { look: 'oboroBreezecaller', name: 'Oboro Breezecaller', home: [1], strength: 4, pace: [1.02, 1.16], life: [14, 24], poise: 0.15, jumps: true, girth: [0.5, 0.5, 2.1] },
  { look: 'kagemaro', name: 'Kagemaro, First to Suffer', home: [2], strength: 2, pace: [0.62, 0.8], life: [28, 38], poise: 0.75, girth: [1.15, 1.1, 2.1] },
  { look: 'adamaro', name: 'Adamaro, First to Desire', home: [3], strength: 3, pace: [0.9, 1.08], life: [22, 34], poise: 0.5, girth: [0.85, 0.65, 2.3] },
  { look: 'arashi', name: 'Arashi, the Sky Asunder', home: [4], strength: 3, pace: [0.78, 0.96], life: [28, 40], poise: 0.7, jumps: true, girth: [1.05, 0.95, 2.4] },
]
