import type { Rival } from '../mobs.ts'

export const DRAGONSMAZE: Rival[] = [
  { look: 'voiceOfResurgence', name: 'Voice of Resurgence', home: [0, 4], strength: 4, pace: [1.02, 1.16], life: [16, 26], poise: 0.3, jumps: true, girth: [0.75, 1, 2.6] },
  { look: 'ruricTharTheUnbowed', name: 'Ruric Thar, the Unbowed', home: [3, 4], strength: 4, pace: [0.66, 0.84], life: [30, 40], poise: 0.75, girth: [1.2, 0.85, 3.7], grip: 7 },
  { look: 'bloodBaronOfVizkopa', name: 'Blood Baron of Vizkopa', home: [0, 2], strength: 5, pace: [0.9, 1.06], life: [20, 30], poise: 0.35, girth: [0.55, 0.5, 2.7] },
  { look: 'savagebornHydra', name: 'Savageborn Hydra', home: [3, 4], strength: 3, pace: [0.72, 0.92], life: [28, 38], poise: 0.65, girth: [1.6, 1.6, 3.3], grip: 6 },
  { look: 'masterOfCruelties', name: 'Master of Cruelties', home: [2, 3], strength: 2, pace: [0.82, 1], life: [22, 32], poise: 0.6, girth: [0.8, 0.6, 3.4] },
]
