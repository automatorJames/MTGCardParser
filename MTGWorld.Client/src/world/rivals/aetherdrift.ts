import type { Rival } from '../mobs.ts'

export const AETHERDRIFT: Rival[] = [
  { look: 'lootThePathfinder', name: 'Loot, the Pathfinder', home: [1, 3, 4], strength: 4, pace: [1.06, 1.18], life: [12, 20], poise: 0.05, jumps: true, girth: [0.5, 0.5, 1.6] },
  { look: 'ketramoseTheNewDawn', name: 'Ketramose, the New Dawn', home: [0, 2], strength: 3, pace: [0.6, 0.78], life: [32, 40], poise: 0.8, girth: [0.8, 0.5, 3.2] },
  { look: 'hazoretGodseeker', name: 'Hazoret, Godseeker', home: [3], strength: 2, pace: [1, 1.16], life: [26, 36], poise: 0.6, girth: [0.5, 0.5, 3] },
  { look: 'theSpeedDemon', name: 'The Speed Demon', home: [2], strength: 4, pace: [1.1, 1.2], life: [28, 38], poise: 0.6, jumps: true, grip: 4, girth: [0.9, 0.8, 2.6] },
  { look: 'zahurGlorysPast', name: "Zahur, Glory's Past", home: [0, 2], strength: 2, pace: [1.04, 1.18], life: [22, 32], poise: 0.55, grip: 5, girth: [0.9, 0.8, 2.5] },
]
