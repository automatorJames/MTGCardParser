import type { Rival } from '../mobs.ts'

export const SPIDERMAN: Rival[] = [
  { look: 'radioactiveSpider', name: 'Radioactive Spider', home: [4], strength: 4, pace: [1, 1.16], life: [10, 18], poise: 0.1, jumps: true, girth: [0.6, 0.5, 2] },
  { look: 'cityPigeon', name: 'City Pigeon', home: [0], strength: 4, pace: [1.02, 1.18], life: [10, 16], poise: 0.05, jumps: true, girth: [0.6, 0.55, 1.9] },
  { look: 'taxiDriver', name: 'Taxi Driver', home: [3], strength: 2, pace: [1.08, 1.2], life: [20, 30], poise: 0.6, girth: [1.1, 1.4, 2.1], wind: 14, grip: 5 },
  { look: 'flyingOctobot', name: 'Flying Octobot', home: [1], strength: 4, pace: [0.9, 1.06], life: [16, 26], poise: 0.35, jumps: true, girth: [0.8, 0.8, 2.3] },
  { look: 'innerDemonsGangsters', name: 'Inner Demons Gangsters', home: [2], strength: 4, pace: [0.98, 1.14], life: [20, 30], poise: 0.35, girth: [0.5, 0.5, 1.9] },
]
