import type { Rival } from '../mobs.ts'

export const BATTLEFORZENDIKAR: Rival[] = [
  { look: 'ulamogTheCeaselessHunger', name: 'Ulamog, the Ceaseless Hunger', home: [8], strength: 1, pace: [0.55, 0.74], life: [34, 40], poise: 1, girth: [1.1, 1, 3.6], grip: 6 },
  { look: 'dranaLiberatorOfMalakir', name: 'Drana, Liberator of Malakir', home: [2], strength: 5, pace: [1, 1.15], life: [18, 28], poise: 0.25, jumps: true, girth: [0.5, 0.45, 3] },
  { look: 'omnathLocusOfRage', name: 'Omnath, Locus of Rage', home: [3, 4], strength: 4, pace: [0.74, 0.94], life: [28, 38], poise: 0.7, girth: [1.1, 0.9, 4] },
  { look: 'oblivionSower', name: 'Oblivion Sower', home: [8], strength: 3, pace: [0.58, 0.77], life: [30, 40], poise: 0.8, girth: [0.9, 0.9, 3.6] },
  { look: 'ruinProcessor', name: 'Ruin Processor', home: [8], strength: 3, pace: [0.66, 0.86], life: [26, 36], poise: 0.5, girth: [1, 1, 3.6] },
]
