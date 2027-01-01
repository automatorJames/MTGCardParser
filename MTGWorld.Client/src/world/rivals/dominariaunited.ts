import type { Rival } from '../mobs.ts'

export const DOMINARIAUNITED: Rival[] = [
  { look: 'sheoldredApocalypse', name: 'Sheoldred, the Apocalypse', home: [2], strength: 5, pace: [0.78, 0.94], life: [30, 40], poise: 0.75, girth: [0.9, 0.9, 3], wind: 14, grip: 6 },
  { look: 'jodahUnifier', name: 'Jodah, the Unifier', home: [0, 1, 2, 3, 4], strength: 2, pace: [0.96, 1.1], life: [18, 28], poise: 0.2, girth: [0.45, 0.42, 1.9] },
  { look: 'shivanDevastator', name: 'Shivan Devastator', home: [3], strength: 5, pace: [0.94, 1.08], life: [30, 40], poise: 0.65, jumps: true, girth: [1, 1.1, 2.8], grip: 5 },
  { look: 'haughtyDjinn', name: 'Haughty Djinn', home: [1], strength: 5, pace: [0.98, 1.12], life: [18, 28], poise: 0.25, jumps: true, girth: [0.5, 0.45, 2.2] },
  { look: 'llanowarLoamspeaker', name: 'Llanowar Loamspeaker', home: [4], strength: 1, pace: [0.9, 1.06], life: [14, 22], poise: 0.15, girth: [0.5, 0.45, 2] },
]
