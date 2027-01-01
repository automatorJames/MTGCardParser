import type { Rival } from '../mobs.ts'

export const ALARA: Rival[] = [
  { look: 'wildNacatl', name: 'Wild Nacatl', home: [4], strength: 3, pace: [1.05, 1.18], life: [14, 24], poise: 0.2, jumps: true, girth: [0.65, 0.65, 2.4] },
  { look: 'etherswornCanonist', name: 'Ethersworn Canonist', home: [0], strength: 2, pace: [0.86, 1.0], life: [14, 22], poise: 0.3, girth: [0.45, 0.45, 2.4] },
  { look: 'sproutingThrinax', name: 'Sprouting Thrinax', home: [2, 3, 4], strength: 4, pace: [0.86, 1.02], life: [20, 30], poise: 0.5, grip: 7, girth: [1.3, 1.6, 2.5] },
  { look: 'mayael', name: 'Mayael the Anima', home: [0, 3, 4], strength: 3, pace: [0.82, 0.98], life: [16, 26], poise: 0.3, girth: [0.65, 0.5, 2.5] },
  { look: 'broodmateDragon', name: 'Broodmate Dragon', home: [2, 3, 4], strength: 5, pace: [0.94, 1.1], life: [30, 40], poise: 0.6, jumps: true, grip: 6, girth: [1.0, 1.5, 3.4] },
]
