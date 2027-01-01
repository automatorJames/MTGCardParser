import type { Rival } from '../mobs.ts'

export const DARKSTEEL: Rival[] = [
  { look: 'darksteelColossus', name: 'Darksteel Colossus', home: [8], strength: 3, pace: [0.55, 0.74], life: [34, 40], poise: 1, girth: [1.15, 0.7, 4], grip: 6 },
  { look: 'arcboundRavager', name: 'Arcbound Ravager', home: [8], strength: 3, pace: [1.02, 1.16], life: [18, 28], poise: 0.5, girth: [1, 1.1, 2.2] },
  { look: 'slobadGoblinTinkerer', name: 'Slobad, Goblin Tinkerer', home: [3], strength: 2, pace: [0.95, 1.1], life: [12, 20], poise: 0.15, girth: [0.45, 0.42, 2.1] },
  { look: 'memnarch', name: 'Memnarch', home: [1], strength: 3, pace: [0.78, 0.96], life: [28, 38], poise: 0.65, girth: [0.9, 0.9, 3.3] },
  { look: 'chitteringRats', name: 'Chittering Rats', home: [2], strength: 3, pace: [1, 1.14], life: [12, 22], poise: 0.1, girth: [0.6, 0.65, 2] },
]
