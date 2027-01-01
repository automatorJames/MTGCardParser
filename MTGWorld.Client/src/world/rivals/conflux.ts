import type { Rival } from '../mobs.ts'

export const CONFLUX: Rival[] = [
  { look: 'nobleHierarch', name: 'Noble Hierarch', home: [4, 0, 1], strength: 5, pace: [0.92, 1.08], life: [14, 24], poise: 0.1, girth: [0.45, 0.4, 2.3] },
  { look: 'progenitus', name: 'Progenitus', home: [0, 1, 2, 3, 4], strength: 2, pace: [0.56, 0.74], life: [34, 40], poise: 0.85, jumps: true, girth: [1.5, 1.4, 3.6] },
  { look: 'knightOfTheReliquary', name: 'Knight of the Reliquary', home: [4, 0], strength: 3, pace: [0.96, 1.1], life: [18, 28], poise: 0.4, girth: [0.6, 0.45, 2.3] },
  { look: 'malfegor', name: 'Malfegor', home: [2, 3], strength: 4, pace: [0.72, 0.9], life: [32, 40], poise: 0.65, jumps: true, girth: [1.1, 0.8, 3.4] },
  { look: 'masterTransmuter', name: 'Master Transmuter', home: [1], strength: 4, pace: [0.86, 1.02], life: [14, 24], poise: 0.15, girth: [0.5, 0.45, 2.2] },
]
