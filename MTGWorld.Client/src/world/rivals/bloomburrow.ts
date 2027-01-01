import type { Rival } from '../mobs.ts'

export const BLOOMBURROW: Rival[] = [
  { look: 'mabelHeirToCragflame', name: 'Mabel, Heir to Cragflame', home: [0, 3], strength: 4, pace: [1, 1.14], life: [16, 24], poise: 0.3, girth: [0.5, 0.45, 2.1] },
  { look: 'baylenTheHaymaker', name: 'Baylen, the Haymaker', home: [0, 3, 4], strength: 4, pace: [1.06, 1.18], life: [20, 28], poise: 0.35, jumps: true, girth: [0.55, 0.5, 2.4] },
  { look: 'ygraEaterOfAll', name: 'Ygra, Eater of All', home: [2, 4], strength: 5, pace: [0.88, 1.06], life: [32, 40], poise: 0.9, girth: [1.25, 1.5, 3.1], grip: 6 },
  { look: 'mahaItsFeathersNight', name: 'Maha, Its Feathers Night', home: [2], strength: 5, pace: [0.9, 1.1], life: [28, 38], poise: 0.6, jumps: true, girth: [0.9, 0.9, 3.2] },
  { look: 'emberheartChallenger', name: 'Emberheart Challenger', home: [3], strength: 4, pace: [1.04, 1.18], life: [12, 20], poise: 0.15, girth: [0.45, 0.42, 2.1], wind: 12 },
]
