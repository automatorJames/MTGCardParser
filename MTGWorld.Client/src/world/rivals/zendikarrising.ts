import type { Rival } from '../mobs.ts'

export const ZENDIKARRISING: Rival[] = [
  { look: 'omnathLocusOfCreation', name: 'Omnath, Locus of Creation', home: [0, 1, 3, 4], strength: 3, pace: [0.76, 0.96], life: [28, 38], poise: 0.7, girth: [1.1, 0.9, 3.6] },
  { look: 'scuteSwarm', name: 'Scute Swarm', home: [4], strength: 3, pace: [0.86, 1.06], life: [16, 26], poise: 0.5, girth: [1.3, 1.3, 2.4] },
  { look: 'charixTheRagingIsle', name: 'Charix, the Raging Isle', home: [1], strength: 1, pace: [0.52, 0.7], life: [34, 40], poise: 1, girth: [1.7, 1.6, 3], grip: 6 },
  { look: 'nighthawkScavenger', name: 'Nighthawk Scavenger', home: [2], strength: 5, pace: [1.02, 1.17], life: [16, 26], poise: 0.25, jumps: true, girth: [0.6, 0.6, 3] },
  { look: 'moraugFuryOfAkoum', name: 'Moraug, Fury of Akoum', home: [3], strength: 5, pace: [0.82, 1.06], life: [28, 38], poise: 0.8, girth: [1.5, 1.3, 3.2], grip: 6, wind: 12 },
]
