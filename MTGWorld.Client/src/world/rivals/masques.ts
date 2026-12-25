import type { Rival } from '../mobs.ts'

export const MASQUES: Rival[] = [
  { look: 'choManno', name: 'Cho-Manno, Revolutionary', home: [0], strength: 4, pace: [0.9, 1.06], life: [22, 32], poise: 0.95, girth: [0.6, 0.5, 2] },
  { look: 'chamberedNautilus', name: 'Chambered Nautilus', home: [1], strength: 3, pace: [0.72, 0.9], life: [18, 28], poise: 0.4, girth: [0.75, 1, 2.2] },
  { look: 'cateranOverlord', name: 'Cateran Overlord', home: [2], strength: 5, pace: [0.7, 0.88], life: [32, 40], poise: 0.75, girth: [0.9, 0.9, 2.3] },
  { look: 'squee', name: 'Squee, Goblin Nabob', home: [3], strength: 3, pace: [0.94, 1.12], life: [10, 18], poise: 0, girth: [0.55, 0.6, 1.8] },
  { look: 'huntedWumpus', name: 'Hunted Wumpus', home: [4], strength: 4, pace: [0.94, 1.1], life: [30, 40], poise: 0.7, wind: 12, girth: [0.9, 1.1, 2] },
]
