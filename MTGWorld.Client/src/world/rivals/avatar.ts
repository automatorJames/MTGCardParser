import type { Rival } from '../mobs.ts'

export const AVATAR: Rival[] = [
  { look: 'rabarooTroop', name: 'Rabaroo Troop', home: [0], strength: 4, pace: [1.0, 1.16], life: [22, 32], poise: 0.4, jumps: true, girth: [0.8, 0.85, 2.9] },
  { look: 'tigerSeal', name: 'Tiger-Seal', home: [1], strength: 3, pace: [0.66, 0.88], life: [20, 32], poise: 0.5, girth: [0.8, 1.1, 2.7], wind: 11, grip: 5 },
  { look: 'ravenEagle', name: 'Raven Eagle', home: [2], strength: 3, pace: [1.04, 1.18], life: [14, 24], poise: 0.1, jumps: true, girth: [0.64, 0.8, 2.4] },
  { look: 'firebendingStudent', name: 'Firebending Student', home: [3], strength: 1, pace: [0.98, 1.14], life: [12, 20], poise: 0.1, jumps: true, girth: [0.5, 0.45, 2.1] },
  { look: 'badgermoleCub', name: 'Badgermole Cub', home: [4], strength: 5, pace: [0.78, 0.98], life: [16, 28], poise: 0.7, girth: [0.72, 0.95, 1.9] },
]
