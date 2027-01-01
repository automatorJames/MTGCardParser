import type { Rival } from '../mobs.ts'

export const GATEWATCH: Rival[] = [
  { look: 'thoughtKnotSeer', name: 'Thought-Knot Seer', home: [8], strength: 2, pace: [0.72, 0.9], life: [24, 34], poise: 0.7, girth: [1.2, 0.8, 3.4], grip: 7 },
  { look: 'realitySmasher', name: 'Reality Smasher', home: [8], strength: 3, pace: [1.02, 1.17], life: [26, 36], poise: 0.8, girth: [1.1, 1.3, 2.9], grip: 6 },
  { look: 'kozilekTheGreatDistortion', name: 'Kozilek, the Great Distortion', home: [8], strength: 1, pace: [0.55, 0.73], life: [34, 40], poise: 0.95, girth: [1.1, 0.9, 3.9], grip: 6 },
  { look: 'stormchaserMage', name: 'Stormchaser Mage', home: [1, 3], strength: 4, pace: [1.04, 1.18], life: [14, 22], poise: 0.2, jumps: true, girth: [0.6, 0.6, 2.8] },
  { look: 'linvalaThePreserver', name: 'Linvala, the Preserver', home: [0], strength: 5, pace: [0.86, 1.04], life: [26, 36], poise: 0.5, jumps: true, girth: [0.8, 0.8, 3] },
]
