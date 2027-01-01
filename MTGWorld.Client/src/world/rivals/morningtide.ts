import type { Rival } from '../mobs.ts'

export const MORNINGTIDE: Rival[] = [
  { look: 'reveillark', name: 'Reveillark', home: [0], strength: 4, pace: [0.92, 1.08], life: [22, 32], poise: 0.35, jumps: true, girth: [1.15, 0.9, 3.5] },
  { look: 'vendilionClique', name: 'Vendilion Clique', home: [1], strength: 5, pace: [1.05, 1.18], life: [14, 22], poise: 0.15, jumps: true, girth: [1.05, 0.95, 2.9] },
  { look: 'maralen', name: 'Maralen of the Mornsong', home: [2], strength: 3, pace: [0.92, 1.06], life: [16, 26], poise: 0.3, girth: [0.45, 0.42, 2.7] },
  { look: 'countrysideCrusher', name: 'Countryside Crusher', home: [3], strength: 5, pace: [0.66, 0.86], life: [30, 40], poise: 0.75, girth: [0.95, 0.85, 3.5] },
  { look: 'chameleonColossus', name: 'Chameleon Colossus', home: [4], strength: 4, pace: [0.62, 0.8], life: [32, 40], poise: 0.7, girth: [1.0, 1.1, 3.6] },
]
