import type { Rival } from '../mobs.ts'

export const KARLOVMANOR: Rival[] = [
  { look: 'alquistProft', name: 'Alquist Proft, Master Sleuth', home: [0, 1], strength: 4, pace: [0.92, 1.08], life: [16, 26], poise: 0.2, girth: [0.5, 0.45, 2.4] },
  { look: 'massacreGirl', name: 'Massacre Girl, Known Killer', home: [2], strength: 3, pace: [1.02, 1.16], life: [16, 26], poise: 0.15, jumps: true, girth: [0.5, 0.45, 2.4] },
  { look: 'krenkoBaron', name: 'Krenko, Baron of Tin Street', home: [3], strength: 4, pace: [0.9, 1.06], life: [18, 28], poise: 0.3, girth: [0.6, 0.55, 2.6] },
  { look: 'aureliaLaw', name: 'Aurelia, the Law Above', home: [0, 3], strength: 4, pace: [1.02, 1.17], life: [26, 36], poise: 0.45, jumps: true, girth: [0.8, 0.8, 3] },
  { look: 'veinRipper', name: 'Vein Ripper', home: [2], strength: 5, pace: [0.86, 1.02], life: [26, 38], poise: 0.5, jumps: true, girth: [0.6, 0.55, 3] },
]
