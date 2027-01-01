import type { Rival } from '../mobs.ts'

export const BORNOFTHEGODS: Rival[] = [
  { look: 'brimaz', name: 'Brimaz, King of Oreskos', home: [0], strength: 5, pace: [1, 1.14], life: [24, 34], poise: 0.5, jumps: true, girth: [0.5, 0.45, 2.3] },
  { look: 'kiorasFollower', name: "Kiora's Follower", home: [1, 4], strength: 3, pace: [0.95, 1.1], life: [16, 26], poise: 0.25, girth: [0.45, 0.4, 2.5] },
  { look: 'painSeer', name: 'Pain Seer', home: [2], strength: 2, pace: [0.84, 1.02], life: [10, 18], poise: 0.1, girth: [0.42, 0.42, 2.45] },
  { look: 'courserOfKruphix', name: 'Courser of Kruphix', home: [4], strength: 4, pace: [1.05, 1.18], life: [20, 32], poise: 0.5, jumps: true, girth: [0.45, 0.9, 2.9] },
  { look: 'xenagos', name: 'Xenagos, God of Revels', home: [3, 4], strength: 4, pace: [0.72, 0.92], life: [30, 40], poise: 0.75, girth: [0.75, 0.7, 3.4] },
]
