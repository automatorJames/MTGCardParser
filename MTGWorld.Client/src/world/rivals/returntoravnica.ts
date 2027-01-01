import type { Rival } from '../mobs.ts'

export const RETURNTORAVNICA: Rival[] = [
  { look: 'deathriteShaman', name: 'Deathrite Shaman', home: [2, 4], strength: 4, pace: [0.94, 1.08], life: [14, 24], poise: 0.2, girth: [0.5, 0.45, 2.1] },
  { look: 'rakdosLordOfRiots', name: 'Rakdos, Lord of Riots', home: [2, 3], strength: 5, pace: [0.7, 0.88], life: [32, 40], poise: 0.75, jumps: true, girth: [1.1, 0.9, 3.4] },
  { look: 'trostani', name: "Trostani, Selesnya's Voice", home: [0, 4], strength: 4, pace: [0.6, 0.78], life: [26, 36], poise: 0.7, girth: [0.95, 0.8, 3] },
  { look: 'nivMizzetDracogenius', name: 'Niv-Mizzet, Dracogenius', home: [1, 3], strength: 2, pace: [0.9, 1.05], life: [30, 40], poise: 0.65, jumps: true, girth: [1.1, 1.6, 2.7] },
  { look: 'packRat', name: 'Pack Rat', home: [2], strength: 4, pace: [1.04, 1.17], life: [12, 22], poise: 0.15, girth: [0.75, 1.2, 1.9] },
]
