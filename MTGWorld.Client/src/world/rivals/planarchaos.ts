import type { Rival } from '../mobs.ts'

export const PLANARCHAOS: Rival[] = [
  { look: 'akromaAngelOfFury', name: 'Akroma, Angel of Fury', home: [3], strength: 2, pace: [1.0, 1.14], life: [30, 40], poise: 0.6, jumps: true, girth: [0.6, 0.6, 2.7] },
  { look: 'mirriTheCursed', name: 'Mirri the Cursed', home: [2], strength: 5, pace: [1.05, 1.18], life: [16, 26], poise: 0.3, jumps: true, girth: [0.7, 0.7, 2.4] },
  { look: 'braids', name: 'Braids, Conjurer Adept', home: [1], strength: 3, pace: [0.94, 1.08], life: [14, 24], poise: 0.1, girth: [0.45, 0.4, 2.2] },
  { look: 'timbermare', name: 'Timbermare', home: [4], strength: 5, pace: [1.06, 1.18], life: [24, 34], poise: 0.65, jumps: true, girth: [0.7, 1.3, 2.6], wind: 7, grip: 6 },
  { look: 'calciderm', name: 'Calciderm', home: [0], strength: 4, pace: [0.9, 1.06], life: [26, 36], poise: 0.7, girth: [1.0, 1.5, 2.8], wind: 8 },
]
