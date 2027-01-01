import type { Rival } from '../mobs.ts'

export const IXALAN: Rival[] = [
  { look: 'ripjawRaptor', name: 'Ripjaw Raptor', home: [4], strength: 3, pace: [1.04, 1.18], life: [24, 34], poise: 0.5, jumps: true, girth: [0.75, 1.1, 2.5], wind: 12 },
  { look: 'kopalaWardenOfWaves', name: 'Kopala, Warden of Waves', home: [1], strength: 3, pace: [0.95, 1.08], life: [16, 25], poise: 0.3, girth: [0.5, 0.5, 2.2] },
  { look: 'captainLanneryStorm', name: 'Captain Lannery Storm', home: [3], strength: 2, pace: [1, 1.15], life: [14, 23], poise: 0.25, girth: [0.5, 0.5, 2.1] },
  { look: 'gishathSunsAvatar', name: "Gishath, Sun's Avatar", home: [0, 3, 4], strength: 4, pace: [0.72, 0.94], life: [32, 40], poise: 0.9, girth: [1.1, 1.6, 3.2], wind: 14, grip: 6 },
  { look: 'vonaButcherOfMagan', name: 'Vona, Butcher of Magan', home: [0, 2], strength: 5, pace: [0.92, 1.08], life: [22, 32], poise: 0.45, girth: [0.5, 0.5, 2.1] },
]
