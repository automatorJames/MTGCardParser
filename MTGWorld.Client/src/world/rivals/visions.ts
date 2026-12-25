import type { Rival } from '../mobs.ts'

export const VISIONS: Rival[] = [
  { look: 'archangel', name: 'Archangel', home: [0], strength: 5, pace: [0.96, 1.1], life: [28, 38], poise: 0.45, jumps: true, girth: [0.65, 0.6, 2] },
  { look: 'manOWar', name: "Man-o'-War", home: [1], strength: 4, pace: [0.86, 1.04], life: [14, 24], poise: 0.05, jumps: true, girth: [0.65, 0.65, 2.3] },
  { look: 'nekrataal', name: 'Nekrataal', home: [2], strength: 4, pace: [0.98, 1.13], life: [18, 28], poise: 0.3, girth: [0.55, 0.45, 2.1] },
  { look: 'bogardanPhoenix', name: 'Bogardan Phoenix', home: [3], strength: 4, pace: [1.04, 1.18], life: [20, 32], poise: 0.2, jumps: true, girth: [0.7, 0.6, 2.4] },
  { look: 'uktabiOrangutan', name: 'Uktabi Orangutan', home: [4], strength: 3, pace: [0.94, 1.1], life: [16, 28], poise: 0.4, jumps: true, girth: [0.75, 0.65, 2.3] },
]
