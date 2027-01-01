import type { Rival } from '../mobs.ts'

export const CRIMSONVOW: Rival[] = [
  { look: 'toxrillTheCorrosive', name: 'Toxrill, the Corrosive', home: [1, 2], strength: 3, pace: [0.52, 0.68], life: [30, 40], poise: 0.9, wind: 24, grip: 6, girth: [2.0, 1.75, 3.9] },
  { look: 'hullbreakerHorror', name: 'Hullbreaker Horror', home: [1], strength: 1, pace: [0.55, 0.72], life: [32, 40], poise: 0.95, wind: 18, grip: 6, girth: [1.4, 1.25, 5.0] },
  { look: 'cemeteryGatekeeper', name: 'Cemetery Gatekeeper', home: [3], strength: 3, pace: [0.95, 1.1], life: [18, 26], poise: 0.4, still: true, girth: [0.8, 0.6, 2.6] },
  { look: 'halanaAndAlenaPartners', name: 'Halana and Alena, Partners', home: [3, 4], strength: 5, pace: [1.0, 1.14], life: [22, 30], poise: 0.35, jumps: true, girth: [1.25, 1.1, 2.6] },
  { look: 'anjeMaidOfDishonor', name: 'Anje, Maid of Dishonor', home: [2, 3], strength: 5, pace: [0.8, 0.98], life: [20, 30], poise: 0.45, girth: [1.9, 1.1, 2.7] },
]
