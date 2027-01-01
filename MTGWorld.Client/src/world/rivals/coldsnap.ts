import type { Rival } from '../mobs.ts'

export const COLDSNAP: Rival[] = [
  { look: 'arcumDagsson', name: 'Arcum Dagsson', home: [1], strength: 2, pace: [0.86, 1.0], life: [16, 24], poise: 0.2, girth: [0.6, 0.6, 2.5] },
  { look: 'ohranViper', name: 'Ohran Viper', home: [4], strength: 3, pace: [1.0, 1.14], life: [16, 26], poise: 0.3, jumps: true, girth: [0.85, 0.9, 2.9] },
  { look: 'haakon', name: 'Haakon, Stromgald Scourge', home: [2], strength: 4, pace: [0.92, 1.06], life: [22, 32], poise: 0.6, girth: [0.8, 0.5, 2.5] },
  { look: 'jotunGrunt', name: 'Jötun Grunt', home: [0], strength: 3, pace: [0.66, 0.84], life: [28, 38], poise: 0.8, grip: 7, girth: [1.1, 0.95, 3.5] },
  { look: 'stalkingYeti', name: 'Stalking Yeti', home: [3], strength: 3, pace: [0.96, 1.12], life: [24, 34], poise: 0.6, jumps: true, girth: [1.4, 1.1, 3.1] },
]
