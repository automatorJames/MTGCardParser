import type { Rival } from '../mobs.ts'

export const LEGACY: Rival[] = [
  { look: 'motherOfRunes', name: 'Mother of Runes', home: [0], strength: 4, pace: [0.86, 1.02], life: [16, 24], poise: 0.4, girth: [0.7, 0.7, 2.7] },
  { look: 'bouncingBeebles', name: 'Bouncing Beebles', home: [1], strength: 3, pace: [1.05, 1.18], life: [10, 18], poise: 0, jumps: true, girth: [1.05, 0.95, 2] },
  { look: 'phyrexianPlaguelord', name: 'Phyrexian Plaguelord', home: [2], strength: 5, pace: [0.78, 0.94], life: [28, 38], poise: 0.7, girth: [0.75, 0.9, 3.5] },
  { look: 'goblinWelder', name: 'Goblin Welder', home: [3], strength: 3, pace: [0.98, 1.14], life: [14, 22], poise: 0.15, girth: [0.7, 0.75, 2.2] },
  { look: 'derangedHermit', name: 'Deranged Hermit', home: [4], strength: 4, pace: [0.9, 1.08], life: [18, 28], poise: 0.3, girth: [0.8, 0.7, 2.6] },
]
