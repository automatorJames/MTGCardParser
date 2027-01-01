import type { Rival } from '../mobs.ts'

export const ETERNITIES: Rival[] = [
  { look: 'cosmograndZenith', name: 'Cosmogrand Zenith', home: [0], strength: 4, pace: [1, 1.14], life: [20, 30], poise: 0.35, girth: [0.5, 0.48, 2.3] },
  { look: 'quantumRiddler', name: 'Quantum Riddler', home: [1], strength: 3, pace: [0.88, 1.06], life: [28, 38], poise: 0.6, jumps: true, girth: [0.8, 1.4, 2.7] },
  { look: 'starfieldVocalist', name: 'Starfield Vocalist', home: [1], strength: 1, pace: [0.94, 1.08], life: [16, 26], poise: 0.2, girth: [0.5, 0.45, 2.3] },
  { look: 'cosmogoyf', name: 'Cosmogoyf', home: [2, 4], strength: 2, pace: [0.78, 0.96], life: [26, 38], poise: 0.65, grip: 7, girth: [1.1, 1, 2.7] },
  { look: 'ouroboroid', name: 'Ouroboroid', home: [4], strength: 5, pace: [0.62, 0.84], life: [28, 40], poise: 0.8, grip: 6, girth: [1.1, 1.1, 3.2] },
]
