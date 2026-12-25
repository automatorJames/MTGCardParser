import type { Rival } from '../mobs.ts'

export const ICE_AGE: Rival[] = [
  { look: 'blinkingSpirit', name: 'Blinking Spirit', home: [0], strength: 3, pace: [1.0, 1.16], life: [12, 20], poise: 0, jumps: true, girth: [0.5, 0.6, 1.8] },
  { look: 'polarKraken', name: 'Polar Kraken', home: [1], strength: 2, pace: [0.52, 0.7], life: [34, 40], poise: 0.85, girth: [1.2, 1.3, 2.7] },
  { look: 'knightOfStromgald', name: 'Knight of Stromgald', home: [2], strength: 3, pace: [0.95, 1.1], life: [16, 26], poise: 0.4, girth: [0.5, 0.4, 1.9] },
  { look: 'karplusanYeti', name: 'Karplusan Yeti', home: [3], strength: 3, pace: [0.9, 1.08], life: [22, 32], poise: 0.5, jumps: true, girth: [0.65, 0.55, 2] },
  { look: 'woollyMammoths', name: 'Woolly Mammoths', home: [4], strength: 4, pace: [0.7, 0.9], life: [28, 38], poise: 0.7, girth: [0.85, 1.2, 2.3] },
]
