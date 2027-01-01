import type { Rival } from '../mobs.ts'

export const WAROFTHESPARK: Rival[] = [
  { look: 'godEternalOketra', name: 'God-Eternal Oketra', home: [0], strength: 3, pace: [0.85, 1], life: [26, 36], poise: 0.6, girth: [0.6, 0.5, 2.5] },
  { look: 'godEternalKefnet', name: 'God-Eternal Kefnet', home: [1], strength: 4, pace: [0.95, 1.1], life: [24, 34], poise: 0.4, jumps: true, girth: [0.6, 0.55, 2.6] },
  { look: 'godEternalBontu', name: 'God-Eternal Bontu', home: [2], strength: 3, pace: [0.76, 0.92], life: [30, 40], poise: 0.8, girth: [0.8, 0.75, 2.7], grip: 7 },
  { look: 'featherTheRedeemed', name: 'Feather, the Redeemed', home: [3, 0], strength: 2, pace: [1.02, 1.17], life: [18, 28], poise: 0.45, jumps: true, girth: [0.65, 0.55, 2.3] },
  { look: 'roaleskApexHybrid', name: 'Roalesk, Apex Hybrid', home: [4, 1], strength: 4, pace: [0.95, 1.12], life: [22, 32], poise: 0.4, jumps: true, girth: [0.65, 0.6, 2.3] },
]
