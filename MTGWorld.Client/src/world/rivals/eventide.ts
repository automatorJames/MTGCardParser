import type { Rival } from '../mobs.ts'

export const EVENTIDE: Rival[] = [
  { look: 'figureOfDestiny', name: 'Figure of Destiny', home: [0, 3], strength: 4, pace: [0.94, 1.1], life: [16, 26], poise: 0.3, girth: [0.7, 0.55, 2.1] },
  { look: 'ashlingTheExtinguisher', name: 'Ashling, the Extinguisher', home: [2], strength: 3, pace: [1.02, 1.16], life: [18, 28], poise: 0.3, jumps: true, girth: [0.6, 0.65, 2.4] },
  { look: 'divinityOfPride', name: 'Divinity of Pride', home: [0, 2], strength: 5, pace: [0.94, 1.1], life: [26, 36], poise: 0.45, jumps: true, girth: [0.7, 0.7, 2.9] },
  { look: 'wistfulSelkie', name: 'Wistful Selkie', home: [1, 4], strength: 2, pace: [0.7, 0.88], life: [12, 20], poise: 0.35, girth: [1.15, 1.35, 2.4] },
  { look: 'primalcrux', name: 'Primalcrux', home: [4], strength: 5, pace: [0.56, 0.74], life: [32, 40], poise: 0.85, girth: [1.3, 1.6, 2.9], grip: 6 },
]
