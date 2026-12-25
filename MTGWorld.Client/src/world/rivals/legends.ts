import type { Rival } from '../mobs.ts'

export const LEGENDS: Rival[] = [
  { look: 'nicolBolas', name: 'Nicol Bolas', home: [1, 2, 3], strength: 5, pace: [0.6, 0.78], life: [34, 40], poise: 0.75, jumps: true, girth: [0.75, 0.6, 2.6] },
  { look: 'dakkonBlackblade', name: 'Dakkon Blackblade', home: [0, 1, 2], strength: 4, pace: [0.9, 1.06], life: [22, 32], poise: 0.5, girth: [0.5, 0.45, 2] },
  { look: 'jeditOjanen', name: 'Jedit Ojanen', home: [0, 1], strength: 3, pace: [1.02, 1.16], life: [20, 30], poise: 0.4, jumps: true, girth: [0.48, 0.45, 1.95] },
  { look: 'solkanar', name: "Sol'kanar the Swamp King", home: [1, 2, 3], strength: 4, pace: [0.7, 0.88], life: [28, 38], poise: 0.65, girth: [0.75, 0.55, 2.3] },
  { look: 'killerBees', name: 'Killer Bees', home: [4], strength: 3, pace: [1.08, 1.2], life: [10, 18], poise: 0, jumps: true, girth: [0.7, 0.7, 2.1] },
]
