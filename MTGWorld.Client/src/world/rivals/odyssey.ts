import type { Rival } from '../mobs.ts'

export const ODYSSEY: Rival[] = [
  { look: 'lieutenantKirtar', name: 'Lieutenant Kirtar', home: [0], strength: 3, pace: [1.0, 1.15], life: [16, 26], poise: 0.15, jumps: true, girth: [0.5, 0.5, 2.2] },
  { look: 'aboshan', name: 'Aboshan, Cephalid Emperor', home: [1], strength: 3, pace: [0.7, 0.88], life: [24, 34], poise: 0.45, girth: [0.8, 0.75, 2.5] },
  { look: 'psychatog', name: 'Psychatog', home: [1, 2], strength: 5, pace: [0.92, 1.08], life: [22, 34], poise: 0.4, jumps: true, girth: [0.85, 0.8, 2.5] },
  { look: 'kamahl', name: 'Kamahl, Pit Fighter', home: [3], strength: 4, pace: [0.98, 1.12], life: [24, 34], poise: 0.5, girth: [0.6, 0.45, 2] },
  { look: 'wildMongrel', name: 'Wild Mongrel', home: [4], strength: 4, pace: [1.08, 1.2], life: [12, 22], poise: 0.15, jumps: true, girth: [0.5, 1.2, 1.8] },
]
