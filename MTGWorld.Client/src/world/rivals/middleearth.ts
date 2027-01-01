import type { Rival } from '../mobs.ts'

export const MIDDLEEARTH: Rival[] = [
  { look: 'orcishBowmasters', name: 'Orcish Bowmasters', home: [2], strength: 4, pace: [0.95, 1.1], life: [16, 26], poise: 0.35, girth: [1, 0.9, 2.2] },
  { look: 'delightedHalfling', name: 'Delighted Halfling', home: [4], strength: 2, pace: [0.92, 1.08], life: [10, 16], poise: 0.1, girth: [0.5, 0.45, 2] },
  { look: 'oliphaunt', name: 'Oliphaunt', home: [3], strength: 4, pace: [0.62, 0.84], life: [34, 40], poise: 1, girth: [1.3, 1.6, 4], grip: 5 },
  { look: 'eaglesOfTheNorth', name: 'Eagles of the North', home: [0], strength: 3, pace: [1.05, 1.18], life: [20, 30], poise: 0.4, jumps: true, girth: [0.9, 1, 2.6], grip: 6 },
  { look: 'rangersOfIthilien', name: 'Rangers of Ithilien', home: [1], strength: 4, pace: [0.98, 1.12], life: [16, 26], poise: 0.35, girth: [0.85, 0.8, 1.9] },
]
