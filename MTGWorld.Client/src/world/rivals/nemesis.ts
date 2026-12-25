import type { Rival } from '../mobs.ts'

export const NEMESIS: Rival[] = [
  { look: 'linSivvi', name: 'Lin Sivvi, Defiant Hero', home: [0], strength: 5, pace: [0.98, 1.13], life: [22, 32], poise: 0.35, girth: [0.5, 0.45, 2] },
  { look: 'sneakyHomunculus', name: 'Sneaky Homunculus', home: [1], strength: 3, pace: [1.02, 1.18], life: [10, 16], poise: 0, jumps: true, girth: [0.55, 0.5, 1.8] },
  { look: 'volrath', name: 'Volrath the Fallen', home: [2], strength: 5, pace: [0.9, 1.06], life: [30, 40], poise: 0.6, girth: [0.6, 0.45, 2.1] },
  { look: 'ancientHydra', name: 'Ancient Hydra', home: [3], strength: 3, pace: [0.64, 0.84], life: [28, 38], poise: 0.65, girth: [1.05, 1.1, 2.3] },
  { look: 'blastoderm', name: 'Blastoderm', home: [4], strength: 4, pace: [0.94, 1.1], life: [24, 34], poise: 0.7, wind: 7, girth: [0.8, 1.2, 2] },
]
