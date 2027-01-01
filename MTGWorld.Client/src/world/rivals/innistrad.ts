import type { Rival } from '../mobs.ts'

export const INNISTRAD: Rival[] = [
  { look: 'snapcasterMage', name: 'Snapcaster Mage', home: [1], strength: 3, pace: [0.95, 1.1], life: [14, 22], poise: 0.15, girth: [0.7, 0.5, 2.3] },
  { look: 'geistOfSaintTraft', name: 'Geist of Saint Traft', home: [0, 1], strength: 4, pace: [0.9, 1.06], life: [16, 26], poise: 0.35, jumps: true, girth: [0.95, 1.1, 2.5] },
  { look: 'oliviaVoldaren', name: 'Olivia Voldaren', home: [2, 3], strength: 5, pace: [1.0, 1.14], life: [22, 32], poise: 0.3, jumps: true, girth: [0.7, 0.6, 2.6] },
  { look: 'championOfTheParish', name: 'Champion of the Parish', home: [0], strength: 3, pace: [0.95, 1.1], life: [16, 26], poise: 0.4, girth: [0.65, 0.55, 2.4] },
  { look: 'creepyDoll', name: 'Creepy Doll', home: [8], strength: 1, pace: [0.66, 0.84], life: [20, 30], poise: 0.6, wind: 20, still: true, girth: [0.6, 0.6, 1.9] },
]
