import type { Rival } from '../mobs.ts'

export const STRONGHOLD: Rival[] = [
  { look: 'nomadsEnKor', name: 'Nomads en-Kor', home: [0], strength: 2, pace: [0.94, 1.08], life: [16, 26], poise: 0.25, girth: [0.6, 0.6, 1.7] },
  { look: 'hammerheadShark', name: 'Hammerhead Shark', home: [1], strength: 2, pace: [1, 1.16], life: [16, 26], poise: 0.3, girth: [0.7, 0.9, 1.6] },
  { look: 'crovaxTheCursed', name: 'Crovax the Cursed', home: [2], strength: 4, pace: [0.98, 1.14], life: [22, 32], poise: 0.35, jumps: true, girth: [0.45, 0.42, 1.8] },
  { look: 'spittingHydra', name: 'Spitting Hydra', home: [3], strength: 5, pace: [0.66, 0.84], life: [32, 40], poise: 0.65, girth: [0.95, 1.05, 2.2] },
  { look: 'wallOfBlossoms', name: 'Wall of Blossoms', home: [4], strength: 3, pace: [0.5, 0.64], life: [26, 36], poise: 0.8, girth: [0.8, 0.45, 1.9] },
]
