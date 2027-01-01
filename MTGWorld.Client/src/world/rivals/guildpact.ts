import type { Rival } from '../mobs.ts'

export const GUILDPACT: Rival[] = [
  { look: 'nivMizzet', name: 'Niv-Mizzet, the Firemind', home: [1, 3], strength: 4, pace: [0.94, 1.08], life: [30, 40], poise: 0.6, jumps: true, girth: [1.3, 1.5, 2.9] },
  { look: 'teysa', name: 'Teysa, Orzhov Scion', home: [0, 2], strength: 5, pace: [0.8, 0.96], life: [18, 28], poise: 0.35, girth: [0.95, 0.9, 2.5] },
  { look: 'borborygmos', name: 'Borborygmos', home: [3, 4], strength: 4, pace: [0.66, 0.84], life: [32, 40], poise: 0.75, girth: [1.1, 0.9, 2.5] },
  { look: 'gelectrode', name: 'Gelectrode', home: [1, 3], strength: 3, pace: [1.0, 1.14], life: [12, 20], poise: 0.05, jumps: true, girth: [0.8, 0.9, 2.2] },
  { look: 'giantSolifuge', name: 'Giant Solifuge', home: [3, 4], strength: 4, pace: [1.08, 1.2], life: [16, 26], poise: 0.3, jumps: true, wind: 14, grip: 7, girth: [1.3, 1.4, 1.7] },
]
