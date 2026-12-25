import type { Rival } from '../mobs.ts'

export const ARABIAN: Rival[] = [
  { look: 'aliFromCairo', name: 'Ali from Cairo', home: [3], strength: 2, pace: [0.92, 1.06], life: [10, 16], poise: 0.9, girth: [0.36, 0.36, 1.75] },
  { look: 'serendibEfreet', name: 'Serendib Efreet', home: [1], strength: 4, pace: [1.0, 1.14], life: [18, 28], poise: 0.25, jumps: true, girth: [0.6, 0.45, 2.2] },
  { look: 'juzamDjinn', name: 'Juzám Djinn', home: [2], strength: 4, pace: [0.66, 0.84], life: [30, 40], poise: 0.65, girth: [0.75, 0.6, 2.1] },
  { look: 'kirdApe', name: 'Kird Ape', home: [3], strength: 3, pace: [1.02, 1.16], life: [14, 24], poise: 0.45, girth: [0.85, 0.85, 1.85] },
  { look: 'erhnamDjinn', name: 'Erhnam Djinn', home: [4], strength: 4, pace: [0.98, 1.14], life: [22, 34], poise: 0.35, jumps: true, girth: [0.55, 0.5, 2] },
]
