import type { Rival } from '../mobs.ts'

export const ECLIPSED: Rival[] = [
  { look: 'bitterbloomBearer', name: 'Bitterbloom Bearer', home: [2], strength: 3, pace: [1.0, 1.14], life: [10, 18], poise: 0.05, jumps: true, girth: [0.7, 0.6, 2.9] },
  { look: 'maralenFaeAscendant', name: 'Maralen, Fae Ascendant', home: [1, 2, 4], strength: 4, pace: [0.94, 1.1], life: [16, 26], poise: 0.15, jumps: true, girth: [0.5, 0.45, 2.5] },
  { look: 'doranBesiegedByTime', name: 'Doran, Besieged by Time', home: [0, 2, 4], strength: 2, pace: [0.58, 0.76], life: [30, 40], poise: 0.8, girth: [1.3, 1.5, 3] },
  { look: 'spinerockTyrant', name: 'Spinerock Tyrant', home: [3], strength: 5, pace: [0.94, 1.1], life: [28, 38], poise: 0.6, jumps: true, girth: [1, 1.4, 3] },
  { look: 'moonshadow', name: 'Moonshadow', home: [2], strength: 3, pace: [0.82, 1.0], life: [20, 32], poise: 0.5, girth: [0.95, 0.8, 3] },
]
