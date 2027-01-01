import type { Rival } from '../mobs.ts'

export const RIVALSOFIXALAN: Rival[] = [
  { look: 'rekindlingPhoenix', name: 'Rekindling Phoenix', home: [3], strength: 5, pace: [1.04, 1.18], life: [18, 28], poise: 0.2, jumps: true, girth: [0.8, 0.8, 2.5] },
  { look: 'ghaltaPrimalHunger', name: 'Ghalta, Primal Hunger', home: [4], strength: 5, pace: [0.72, 0.92], life: [34, 40], poise: 0.85, grip: 5, girth: [1, 1.4, 2.7] },
  { look: 'tetzimocPrimalDeath', name: 'Tetzimoc, Primal Death', home: [2], strength: 3, pace: [0.58, 0.77], life: [32, 40], poise: 0.9, girth: [1.3, 1.4, 2.4] },
  { look: 'elendaTheDuskRose', name: 'Elenda, the Dusk Rose', home: [0, 2], strength: 4, pace: [0.96, 1.12], life: [20, 30], poise: 0.35, jumps: true, girth: [0.5, 0.45, 2.1] },
  { look: 'merfolkMistbinder', name: 'Merfolk Mistbinder', home: [1, 4], strength: 4, pace: [0.98, 1.12], life: [14, 24], poise: 0.15, girth: [0.55, 0.5, 2.3] },
]
