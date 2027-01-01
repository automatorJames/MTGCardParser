import type { Rival } from '../mobs.ts'

export const CORE2021: Rival[] = [
  { look: 'seasonedHallowblade', name: 'Seasoned Hallowblade', home: [0], strength: 3, pace: [1, 1.14], life: [16, 26], poise: 0.35, girth: [0.45, 0.42, 1.8] },
  { look: 'barrinTolarianArchmage', name: 'Barrin, Tolarian Archmage', home: [1], strength: 5, pace: [0.86, 1.02], life: [16, 26], poise: 0.15, girth: [0.5, 0.42, 1.8] },
  { look: 'kaervekTheSpiteful', name: 'Kaervek, the Spiteful', home: [2], strength: 3, pace: [0.92, 1.08], life: [18, 28], poise: 0.25, girth: [0.5, 0.42, 1.8] },
  { look: 'terrorOfThePeaks', name: 'Terror of the Peaks', home: [3], strength: 5, pace: [0.98, 1.12], life: [30, 40], poise: 0.6, jumps: true, girth: [1, 1.2, 2.6] },
  { look: 'elderGargaroth', name: 'Elder Gargaroth', home: [4], strength: 4, pace: [0.6, 0.79], life: [32, 40], poise: 0.8, girth: [1.1, 1.25, 3.2] },
]
