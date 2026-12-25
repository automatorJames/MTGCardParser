import type { Rival } from '../mobs.ts'

export const TEMPEST: Rival[] = [
  { look: 'selenia', name: 'Selenia, Dark Angel', home: [0, 2], strength: 5, pace: [0.98, 1.12], life: [24, 34], poise: 0.35, jumps: true, girth: [0.6, 0.6, 2] },
  { look: 'tradewindRider', name: 'Tradewind Rider', home: [1], strength: 3, pace: [1.02, 1.16], life: [14, 24], poise: 0.05, jumps: true, girth: [0.7, 0.8, 1.9] },
  { look: 'kezzerdrix', name: 'Kezzerdrix', home: [2], strength: 3, pace: [1.04, 1.18], life: [22, 32], poise: 0.45, jumps: true, wind: 7, girth: [0.75, 0.9, 1.8] },
  { look: 'moggFanatic', name: 'Mogg Fanatic', home: [3], strength: 2, pace: [1.05, 1.18], life: [10, 16], poise: 0, jumps: true, girth: [0.45, 0.45, 1.8] },
  { look: 'muscleSliver', name: 'Muscle Sliver', home: [4], strength: 4, pace: [0.94, 1.1], life: [22, 32], poise: 0.5, girth: [0.7, 0.7, 2.1] },
]
