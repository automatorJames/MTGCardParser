import type { Rival } from '../mobs.ts'

export const DUSKMOURN: Rival[] = [
  { look: 'wanderingRescuer', name: 'The Wandering Rescuer', home: [0], strength: 4, pace: [1.04, 1.18], life: [18, 28], poise: 0.3, jumps: true, girth: [0.5, 0.5, 2.4] },
  { look: 'overlordOfTheBalemurk', name: 'Overlord of the Balemurk', home: [2], strength: 3, pace: [0.72, 0.9], life: [26, 36], poise: 0.5, girth: [0.7, 0.6, 3.6] },
  { look: 'valgavoth', name: 'Valgavoth, Terror Eater', home: [2], strength: 2, pace: [0.58, 0.77], life: [32, 40], poise: 0.8, jumps: true, girth: [1, 0.9, 3.4] },
  { look: 'screamingNemesis', name: 'Screaming Nemesis', home: [3], strength: 5, pace: [1.03, 1.17], life: [18, 28], poise: 0.1, jumps: true, girth: [0.9, 0.9, 3.2] },
  { look: 'fearOfMissingOut', name: 'Fear of Missing Out', home: [3], strength: 3, pace: [1.0, 1.15], life: [16, 26], poise: 0.2, wind: 16, girth: [0.8, 0.8, 3.2] },
]
