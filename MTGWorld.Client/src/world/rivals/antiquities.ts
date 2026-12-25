import type { Rival } from '../mobs.ts'

export const ANTIQUITIES: Rival[] = [
  { look: 'triskelion', name: 'Triskelion', home: [8], strength: 3, pace: [0.72, 0.9], life: [24, 34], poise: 0.6, girth: [0.6, 0.55, 2.1] },
  { look: 'suChi', name: 'Su-Chi', home: [8], strength: 3, pace: [0.86, 1.04], life: [24, 34], poise: 0.6, girth: [0.8, 0.55, 2] },
  { look: 'colossusOfSardia', name: 'Colossus of Sardia', home: [8], strength: 3, pace: [0.52, 0.68], life: [34, 40], poise: 0.9, still: true, girth: [0.7, 0.55, 2.5] },
  { look: 'ornithopter', name: 'Ornithopter', home: [8], strength: 1, pace: [0.98, 1.14], life: [10, 14], poise: 0, jumps: true, girth: [0.6, 0.6, 1.7] },
  { look: 'atog', name: 'Atog', home: [3], strength: 2, pace: [1.0, 1.15], life: [12, 22], poise: 0.15, jumps: true, girth: [0.6, 0.5, 1.8] },
]
