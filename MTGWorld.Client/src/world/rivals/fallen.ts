import type { Rival } from '../mobs.ts'

export const FALLEN: Rival[] = [
  { look: 'orderOfLeitbur', name: 'Order of Leitbur', home: [0], strength: 2, pace: [0.95, 1.1], life: [16, 26], poise: 0.35, girth: [0.5, 0.4, 1.9] },
  { look: 'homarid', name: 'Homarid', home: [1], strength: 1, pace: [0.84, 1.02], life: [16, 26], poise: 0.35, girth: [0.6, 0.5, 2] },
  { look: 'orderOfTheEbonHand', name: 'Order of the Ebon Hand', home: [2], strength: 2, pace: [1.04, 1.17], life: [16, 26], poise: 0.35, jumps: true, girth: [0.5, 0.9, 2.1] },
  { look: 'orgg', name: 'Orgg', home: [3], strength: 3, pace: [0.58, 0.77], life: [32, 40], poise: 0.7, girth: [0.95, 0.8, 2.1] },
  { look: 'thallid', name: 'Thallid', home: [4], strength: 2, pace: [0.55, 0.72], life: [10, 18], poise: 0.15, girth: [0.45, 0.45, 1.9] },
]
