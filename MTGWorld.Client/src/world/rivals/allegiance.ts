import type { Rival } from '../mobs.ts'

export const ALLEGIANCE: Rival[] = [
  { look: 'hydroidKrasis', name: 'Hydroid Krasis', home: [1, 4], strength: 3, pace: [0.66, 0.84], life: [30, 40], poise: 0.7, jumps: true, girth: [1.1, 1.1, 3.1] },
  { look: 'judith', name: 'Judith, the Scourge Diva', home: [2, 3], strength: 3, pace: [0.86, 1.02], life: [22, 32], poise: 0.45, girth: [0.8, 0.7, 2.9] },
  { look: 'lavinia', name: 'Lavinia, Azorius Renegade', home: [0, 1], strength: 3, pace: [0.98, 1.12], life: [16, 26], poise: 0.3, girth: [0.45, 0.38, 2.3] },
  { look: 'pteramander', name: 'Pteramander', home: [1], strength: 3, pace: [1.04, 1.17], life: [10, 20], poise: 0.1, jumps: true, girth: [1, 1.1, 1.9] },
  { look: 'seraphOfTheScales', name: 'Seraph of the Scales', home: [0, 2], strength: 4, pace: [0.94, 1.08], life: [24, 34], poise: 0.5, jumps: true, girth: [0.6, 0.55, 2.6] },
]
