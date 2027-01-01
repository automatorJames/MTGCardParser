import type { Rival } from '../mobs.ts'

export const WORLDWAKE: Rival[] = [
  { look: 'stoneforgeMystic', name: 'Stoneforge Mystic', home: [0], strength: 2, pace: [0.78, 0.96], life: [14, 22], poise: 0.3, girth: [1.1, 1.1, 2.7] },
  { look: 'kalastriaHighborn', name: 'Kalastria Highborn', home: [2], strength: 5, pace: [0.86, 1.02], life: [20, 30], poise: 0.35, girth: [0.9, 0.9, 3.2] },
  { look: 'omnathLocusOfMana', name: 'Omnath, Locus of Mana', home: [4], strength: 2, pace: [0.62, 0.82], life: [30, 40], poise: 0.8, girth: [1.1, 0.9, 4], grip: 6 },
  { look: 'abyssalPersecutor', name: 'Abyssal Persecutor', home: [2], strength: 3, pace: [0.84, 1.02], life: [30, 40], poise: 0.75, jumps: true, girth: [1.2, 1, 3.6] },
  { look: 'goblinRoughrider', name: 'Goblin Roughrider', home: [3], strength: 3, pace: [1.04, 1.18], life: [15, 24], poise: 0.45, jumps: true, girth: [1.1, 1.5, 3.5], grip: 7 },
]
