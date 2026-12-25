import type { Rival } from '../mobs.ts'

export const SCOURGE: Rival[] = [
  { look: 'eternalDragon', name: 'Eternal Dragon', home: [0], strength: 4, pace: [0.95, 1.1], life: [30, 38], poise: 0.6, jumps: true, girth: [0.9, 1.1, 2.3] },
  { look: 'scornfulEgotist', name: 'Scornful Egotist', home: [1], strength: 2, pace: [0.85, 1.02], life: [14, 24], poise: 0.2, girth: [0.45, 0.45, 2.1] },
  { look: 'bladewingTheRisen', name: 'Bladewing the Risen', home: [2, 3], strength: 5, pace: [0.88, 1.04], life: [32, 40], poise: 0.7, jumps: true, girth: [0.8, 1.2, 2.4] },
  { look: 'karonaFalseGod', name: 'Karona, False God', home: [0, 1, 2, 3, 4], strength: 4, pace: [0.82, 1], life: [30, 40], poise: 0.8, jumps: true, girth: [0.9, 0.6, 2.9] },
  { look: 'forgottenAncient', name: 'Forgotten Ancient', home: [4], strength: 3, pace: [0.72, 0.92], life: [28, 38], poise: 0.75, girth: [0.75, 0.42, 2.7] },
]
