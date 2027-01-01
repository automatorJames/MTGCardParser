import type { Rival } from '../mobs.ts'

export const THEROS: Rival[] = [
  { look: 'fleecemaneLion', name: 'Fleecemane Lion', home: [0, 4], strength: 3, pace: [1.02, 1.16], life: [20, 30], poise: 0.6, jumps: true, girth: [0.8, 0.9, 2.5] },
  { look: 'thassaGodOfTheSea', name: 'Thassa, God of the Sea', home: [1], strength: 2, pace: [0.7, 0.9], life: [30, 40], poise: 0.85, girth: [0.7, 0.6, 3.5], grip: 6 },
  { look: 'stormbreathDragon', name: 'Stormbreath Dragon', home: [3], strength: 4, pace: [1.02, 1.17], life: [26, 36], poise: 0.45, jumps: true, girth: [0.8, 0.9, 2.8], grip: 7 },
  { look: 'polukranosWorldEater', name: 'Polukranos, World Eater', home: [4], strength: 4, pace: [0.62, 0.82], life: [32, 40], poise: 0.9, girth: [1.3, 1.4, 3.6], grip: 5 },
  { look: 'grayMerchantOfAsphodel', name: 'Gray Merchant of Asphodel', home: [2], strength: 5, pace: [0.68, 0.88], life: [18, 28], poise: 0.35, girth: [0.75, 0.75, 2.4] },
]
