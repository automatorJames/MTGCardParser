import type { Rival } from '../mobs.ts'

export const HOBBIT: Rival[] = [
  { look: 'ironHillsBlacksmith', name: 'Iron Hills Blacksmith', home: [0], strength: 4, pace: [0.88, 1.04], life: [16, 26], poise: 0.45, girth: [0.6, 0.5, 2.2] },
  { look: 'ravenhillFlock', name: 'Ravenhill Flock', home: [1], strength: 4, pace: [1.02, 1.16], life: [10, 18], poise: 0, jumps: true, girth: [0.75, 0.85, 2.4] },
  { look: 'headOfTheHunt', name: 'Head of the Hunt', home: [2], strength: 3, pace: [1.06, 1.18], life: [20, 30], poise: 0.4, jumps: true, girth: [0.7, 1.2, 2.5] },
  { look: 'stoneGiantOfHighPass', name: 'Stone-Giant of High Pass', home: [3], strength: 2, pace: [0.56, 0.75], life: [32, 40], poise: 0.75, girth: [1, 0.65, 3.9] },
  { look: 'giganticBigBear', name: 'Gigantic Big Bear', home: [4], strength: 3, pace: [0.9, 1.08], life: [32, 40], poise: 0.7, grip: 6, girth: [1.3, 1.5, 3] },
]
