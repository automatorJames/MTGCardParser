import type { Rival } from '../mobs.ts'

export const SUPERHEROES: Rival[] = [
  { look: 'crowdOfTrueBelievers', name: 'Crowd of True Believers', home: [0], strength: 3, pace: [0.86, 1.02], life: [14, 24], poise: 0.2, girth: [1.2, 1.15, 1.9] },
  { look: 'giantSizedFlyingAnt', name: 'Giant-Sized Flying Ant', home: [1], strength: 3, pace: [1.02, 1.17], life: [16, 26], poise: 0.15, jumps: true, girth: [0.75, 1.2, 2.2] },
  { look: 'unlivingLegionnaire', name: 'Unliving Legionnaire', home: [2], strength: 4, pace: [0.94, 1.1], life: [16, 26], poise: 0.25, jumps: true, girth: [0.85, 0.75, 2.2] },
  { look: 'guerrillaGorilla', name: 'Guerrilla Gorilla', home: [4], strength: 2, pace: [1.02, 1.16], life: [18, 28], poise: 0.45, jumps: true, girth: [0.75, 0.55, 2.6] },
  { look: 'ravenousTyrannosaurus', name: 'Ravenous Tyrannosaurus', home: [3, 4], strength: 4, pace: [0.84, 1.02], life: [32, 40], poise: 0.75, grip: 4, girth: [1.05, 1.5, 3.2] },
]
