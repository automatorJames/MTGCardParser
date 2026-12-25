import type { Rival } from '../mobs.ts'

export const HOMELANDS: Rival[] = [
  { look: 'tradeCaravan', name: 'Trade Caravan', home: [0], strength: 2, pace: [0.62, 0.8], life: [24, 34], poise: 0.75, girth: [0.7, 1, 1.75] },
  { look: 'giantOyster', name: 'Giant Oyster', home: [1], strength: 3, pace: [0.5, 0.66], life: [20, 30], poise: 0.6, still: true, girth: [0.95, 0.75, 1.6] },
  { look: 'baronSengir', name: 'Baron Sengir', home: [2], strength: 5, pace: [0.95, 1.12], life: [30, 40], poise: 0.6, jumps: true, girth: [0.5, 0.45, 2.2] },
  { look: 'anabaShaman', name: 'Anaba Shaman', home: [3], strength: 3, pace: [0.86, 1.02], life: [18, 28], poise: 0.4, girth: [0.5, 0.45, 2] },
  { look: 'autumnWillow', name: 'Autumn Willow', home: [4], strength: 4, pace: [0.85, 1], life: [24, 34], poise: 0.45, girth: [0.5, 0.45, 2] },
]
