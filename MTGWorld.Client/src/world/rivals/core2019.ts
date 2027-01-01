import type { Rival } from '../mobs.ts'

export const CORE2019: Rival[] = [
  { look: 'resplendentAngel', name: 'Resplendent Angel', home: [0], strength: 5, pace: [1, 1.15], life: [20, 30], poise: 0.35, jumps: true, girth: [0.6, 0.6, 2.6] },
  { look: 'saiMasterThopterist', name: 'Sai, Master Thopterist', home: [1], strength: 5, pace: [0.84, 1], life: [14, 22], poise: 0.1, girth: [0.45, 0.45, 2.2] },
  { look: 'nicolBolasTheRavager', name: 'Nicol Bolas, the Ravager', home: [1, 2, 3], strength: 4, pace: [0.86, 1.06], life: [32, 40], poise: 0.8, jumps: true, girth: [1.2, 1.6, 3.6], grip: 6 },
  { look: 'lathlissDragonQueen', name: 'Lathliss, Dragon Queen', home: [3], strength: 4, pace: [0.68, 0.88], life: [30, 40], poise: 0.75, jumps: true, girth: [1.2, 1.5, 3.8], grip: 6 },
  { look: 'goreclawTerrorOfQalSisma', name: 'Goreclaw, Terror of Qal Sisma', home: [4], strength: 5, pace: [0.78, 1.04], life: [28, 38], poise: 0.85, girth: [1.6, 1.9, 3.4], grip: 5, wind: 14 },
]
