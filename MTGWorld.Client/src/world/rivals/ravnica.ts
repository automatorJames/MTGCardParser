import type { Rival } from '../mobs.ts'

export const RAVNICA: Rival[] = [
  { look: 'darkConfidant', name: 'Dark Confidant', home: [2], strength: 2, pace: [0.96, 1.1], life: [14, 22], poise: 0.1, girth: [0.55, 0.5, 2.4] },
  { look: 'watchwolf', name: 'Watchwolf', home: [0, 4], strength: 4, pace: [1.06, 1.18], life: [16, 26], poise: 0.4, jumps: true, wind: 14, girth: [0.7, 1.4, 2.3] },
  { look: 'golgariGraveTroll', name: 'Golgari Grave-Troll', home: [4], strength: 3, pace: [0.66, 0.84], life: [26, 38], poise: 0.75, grip: 6, girth: [1.3, 0.9, 2.9] },
  { look: 'szadek', name: 'Szadek, Lord of Secrets', home: [1, 2], strength: 4, pace: [0.86, 1.0], life: [24, 34], poise: 0.5, jumps: true, still: true, girth: [0.65, 0.6, 2.5] },
  { look: 'razia', name: 'Razia, Boros Archangel', home: [0, 3], strength: 5, pace: [1.0, 1.14], life: [28, 38], poise: 0.5, jumps: true, girth: [0.8, 0.8, 3.2] },
]
