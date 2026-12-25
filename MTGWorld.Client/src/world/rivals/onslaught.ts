import type { Rival } from '../mobs.ts'

export const ONSLAUGHT: Rival[] = [
  { look: 'catapultMaster', name: 'Catapult Master', home: [0], strength: 4, pace: [0.86, 1.02], life: [20, 30], poise: 0.4, girth: [0.9, 1.4, 2.3] },
  { look: 'ixidor', name: 'Ixidor, Reality Sculptor', home: [1], strength: 3, pace: [0.94, 1.08], life: [16, 26], poise: 0.2, girth: [0.5, 0.45, 1.85] },
  { look: 'visara', name: 'Visara the Dreadful', home: [2], strength: 5, pace: [0.98, 1.12], life: [26, 36], poise: 0.45, jumps: true, girth: [0.6, 0.5, 2.2] },
  { look: 'blisteringFirecat', name: 'Blistering Firecat', home: [3], strength: 5, pace: [1.1, 1.2], life: [18, 28], poise: 0.15, jumps: true, wind: 7, girth: [1, 1.2, 2.2] },
  { look: 'krosanTusker', name: 'Krosan Tusker', home: [4], strength: 4, pace: [0.9, 1.1], life: [28, 38], poise: 0.8, grip: 5, girth: [0.9, 1.4, 2.2] },
]
