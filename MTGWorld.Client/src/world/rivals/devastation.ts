import type { Rival } from '../mobs.ts'

export const DEVASTATION: Rival[] = [
  { look: 'scarabGod', name: 'The Scarab God', home: [1, 2], strength: 4, pace: [0.78, 0.95], life: [30, 40], poise: 0.65, girth: [0.65, 0.55, 3.9] },
  { look: 'locustGod', name: 'The Locust God', home: [1, 3], strength: 3, pace: [0.84, 1.02], life: [28, 38], poise: 0.5, jumps: true, girth: [0.75, 0.65, 4.1] },
  { look: 'scorpionGod', name: 'The Scorpion God', home: [2, 3], strength: 4, pace: [0.62, 0.82], life: [32, 40], poise: 0.85, girth: [1.05, 0.9, 3.7], grip: 7 },
  { look: 'ramunapExcavator', name: 'Ramunap Excavator', home: [4], strength: 2, pace: [0.8, 0.97], life: [18, 27], poise: 0.35, girth: [0.65, 0.65, 2.7] },
  { look: 'earthshakerKhenra', name: 'Earthshaker Khenra', home: [3], strength: 4, pace: [1.03, 1.18], life: [16, 25], poise: 0.3, jumps: true, girth: [0.5, 0.5, 2.6], wind: 13 },
]
