import type { Rival } from '../mobs.ts'

export const DARKASCENSION: Rival[] = [
  { look: 'thalia', name: 'Thalia, Guardian of Thraben', home: [0], strength: 4, pace: [1.02, 1.16], life: [16, 26], poise: 0.3, jumps: true, girth: [0.45, 0.45, 1.9] },
  { look: 'mikaeus', name: 'Mikaeus, the Unhallowed', home: [2], strength: 4, pace: [0.7, 0.88], life: [26, 36], poise: 0.5, girth: [0.7, 0.6, 2.4] },
  { look: 'gravecrawler', name: 'Gravecrawler', home: [2], strength: 2, pace: [0.6, 0.8], life: [10, 18], poise: 0.15, girth: [1, 1.1, 1.6] },
  { look: 'hellrider', name: 'Hellrider', home: [3], strength: 5, pace: [1.06, 1.18], life: [24, 34], poise: 0.5, jumps: true, girth: [0.9, 1.3, 2.7] },
  { look: 'stranglerootGeist', name: 'Strangleroot Geist', home: [4], strength: 3, pace: [0.98, 1.14], life: [14, 22], poise: 0.1, jumps: true, girth: [0.9, 1.05, 2.2] },
]
