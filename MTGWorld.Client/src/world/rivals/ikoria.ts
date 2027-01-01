import type { Rival } from '../mobs.ts'

export const IKORIA: Rival[] = [
  { look: 'lurrus', name: 'Lurrus of the Dream-Den', home: [0, 2], strength: 4, pace: [1.02, 1.16], life: [18, 28], poise: 0.4, jumps: true, girth: [1.05, 1.2, 2.5] },
  { look: 'yorion', name: 'Yorion, Sky Nomad', home: [0, 1], strength: 5, pace: [0.92, 1.08], life: [24, 34], poise: 0.35, jumps: true, girth: [0.5, 1, 2.4] },
  { look: 'zirda', name: 'Zirda, the Dawnwaker', home: [0, 3], strength: 2, pace: [1.05, 1.18], life: [16, 26], poise: 0.25, jumps: true, girth: [0.7, 0.85, 2.7], wind: 14 },
  { look: 'snapdax', name: 'Snapdax, Apex of the Hunt', home: [0, 2, 3], strength: 4, pace: [0.9, 1.06], life: [30, 40], poise: 0.75, jumps: true, girth: [1.3, 1.3, 3.1], grip: 7 },
  { look: 'gemrazer', name: 'Gemrazer', home: [4], strength: 5, pace: [0.88, 1.04], life: [26, 36], poise: 0.65, girth: [1.25, 1.35, 2.8], grip: 7 },
]
