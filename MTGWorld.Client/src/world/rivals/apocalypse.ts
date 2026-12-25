import type { Rival } from '../mobs.ts'

export const APOCALYPSE: Rival[] = [
  { look: 'spiritmonger', name: 'Spiritmonger', home: [2, 4], strength: 5, pace: [0.72, 0.95], life: [32, 40], poise: 0.92, girth: [1.25, 1.2, 2.2] },
  { look: 'mysticSnake', name: 'Mystic Snake', home: [1, 4], strength: 4, pace: [0.92, 1.12], life: [18, 28], poise: 0.4, girth: [0.95, 0.9, 2.5] },
  { look: 'goblinLegionnaire', name: 'Goblin Legionnaire', home: [0, 3], strength: 3, pace: [0.95, 1.12], life: [12, 22], poise: 0.15, girth: [0.5, 0.45, 1.95] },
  { look: 'spectralLynx', name: 'Spectral Lynx', home: [0], strength: 4, pace: [1.06, 1.18], life: [12, 22], poise: 0.1, jumps: true, wind: 13, girth: [0.6, 1.15, 1.9] },
  { look: 'phyrexianRager', name: 'Phyrexian Rager', home: [2], strength: 3, pace: [0.82, 1.02], life: [20, 32], poise: 0.6, girth: [0.95, 0.85, 2.5] },
]
