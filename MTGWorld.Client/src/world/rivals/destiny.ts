import type { Rival } from '../mobs.ts'

export const DESTINY: Rival[] = [
  { look: 'academyRector', name: 'Academy Rector', home: [0], strength: 4, pace: [0.8, 0.98], life: [14, 24], poise: 0.15, girth: [0.46, 0.48, 2.1] },
  { look: 'thievingMagpie', name: 'Thieving Magpie', home: [1], strength: 4, pace: [1.06, 1.2], life: [12, 20], poise: 0.05, jumps: true, girth: [0.62, 0.8, 2.1] },
  { look: 'phyrexianNegator', name: 'Phyrexian Negator', home: [2], strength: 5, pace: [1.0, 1.16], life: [24, 34], poise: 0.5, girth: [0.8, 0.95, 2.6] },
  { look: 'covetousDragon', name: 'Covetous Dragon', home: [3], strength: 5, pace: [0.72, 0.92], life: [30, 40], poise: 0.7, jumps: true, girth: [1.05, 1.05, 2.7] },
  { look: 'masticore', name: 'Masticore', home: [8], strength: 4, pace: [0.98, 1.14], life: [24, 34], poise: 0.6, jumps: true, girth: [0.9, 1.15, 2.4] },
]
