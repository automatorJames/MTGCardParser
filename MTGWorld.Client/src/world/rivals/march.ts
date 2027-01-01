import type { Rival } from '../mobs.ts'

export const MARCH: Rival[] = [
  { look: 'thaliaAndTheGitrogMonster', name: 'Thalia and The Gitrog Monster', home: [0, 2, 4], strength: 4, pace: [0.86, 1.04], life: [26, 38], poise: 0.6, jumps: true, girth: [1.6, 1.7, 3.2] },
  { look: 'faerieMastermind', name: 'Faerie Mastermind', home: [1], strength: 5, pace: [1.05, 1.18], life: [12, 20], poise: 0.05, jumps: true, girth: [0.5, 0.45, 2.6] },
  { look: 'chromeHostSeedshark', name: 'Chrome Host Seedshark', home: [1], strength: 2, pace: [0.98, 1.14], life: [16, 26], poise: 0.3, jumps: true, girth: [0.9, 1.9, 2.4], grip: 6 },
  { look: 'zimoneAndDina', name: 'Zimone and Dina', home: [1, 2, 4], strength: 3, pace: [0.88, 1.04], life: [16, 26], poise: 0.1, girth: [1.2, 1.1, 3] },
  { look: 'ghaltaAndMavren', name: 'Ghalta and Mavren', home: [0, 4], strength: 3, pace: [0.62, 0.82], life: [32, 40], poise: 0.9, girth: [1.6, 1.9, 3.8], grip: 5 },
]
