import type { Rival } from '../mobs.ts'

export const PLANESHIFT: Rival[] = [
  { look: 'meddlingMage', name: 'Meddling Mage', home: [0, 1], strength: 4, pace: [0.94, 1.08], life: [14, 24], poise: 0.15, girth: [0.45, 0.42, 1.9] },
  { look: 'cavernHarpy', name: 'Cavern Harpy', home: [1, 2], strength: 4, pace: [1.04, 1.18], life: [14, 24], poise: 0.1, jumps: true, girth: [0.55, 0.6, 2.2] },
  { look: 'flametongueKavu', name: 'Flametongue Kavu', home: [3], strength: 5, pace: [0.96, 1.12], life: [20, 30], poise: 0.4, girth: [0.85, 1.1, 2.1] },
  { look: 'nemata', name: 'Nemata, Grove Guardian', home: [4], strength: 4, pace: [0.6, 0.78], life: [28, 38], poise: 0.7, girth: [0.6, 0.6, 2.4] },
  { look: 'draco', name: 'Draco', home: [8], strength: 3, pace: [0.66, 0.86], life: [34, 40], poise: 0.85, jumps: true, wind: 14, girth: [0.85, 1.4, 2.2] },
]
