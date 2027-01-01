import type { Rival } from '../mobs.ts'

export const BROTHERSWAR: Rival[] = [
  { look: 'urzaPrinceOfKroog', name: 'Urza, Prince of Kroog', home: [0, 1], strength: 5, pace: [0.9, 1.05], life: [18, 28], poise: 0.3, girth: [0.55, 0.5, 2.3] },
  { look: 'mishraTamerOfMakFawa', name: 'Mishra, Tamer of Mak Fawa', home: [2, 3], strength: 2, pace: [0.95, 1.1], life: [22, 32], poise: 0.5, girth: [1.1, 1.1, 2.9] },
  { look: 'phyrexianFleshgorger', name: 'Phyrexian Fleshgorger', home: [2], strength: 5, pace: [0.72, 0.94], life: [30, 40], poise: 0.85, girth: [1.1, 1.2, 3.1], grip: 6 },
  { look: 'cityscapeLeveler', name: 'Cityscape Leveler', home: [8], strength: 2, pace: [0.52, 0.7], life: [32, 40], poise: 0.95, girth: [1.7, 1.5, 3.7], grip: 5 },
  { look: 'gixYawgmothPraetor', name: 'Gix, Yawgmoth Praetor', home: [2], strength: 4, pace: [0.92, 1.08], life: [22, 32], poise: 0.4, jumps: true, girth: [0.6, 0.55, 2.6] },
]
