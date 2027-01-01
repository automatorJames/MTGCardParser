import type { Rival } from '../mobs.ts'

export const KALADESH: Rival[] = [
  { look: 'torrentialGearhulk', name: 'Torrential Gearhulk', home: [1], strength: 2, pace: [0.58, 0.77], life: [30, 40], poise: 0.85, girth: [1.3, 0.9, 3.4], grip: 5 },
  { look: 'rashmiEternitiesCrafter', name: 'Rashmi, Eternities Crafter', home: [1, 4], strength: 4, pace: [0.9, 1.06], life: [16, 26], poise: 0.15, girth: [0.45, 0.42, 2.2] },
  { look: 'bristlingHydra', name: 'Bristling Hydra', home: [4], strength: 4, pace: [0.74, 0.94], life: [28, 38], poise: 0.7, girth: [1.3, 1.3, 3.2], grip: 6 },
  { look: 'padeemConsulOfInnovation', name: 'Padeem, Consul of Innovation', home: [1], strength: 2, pace: [0.76, 0.96], life: [14, 24], poise: 0.1, girth: [0.5, 0.42, 2.3] },
  { look: 'depalaPilotExemplar', name: 'Depala, Pilot Exemplar', home: [0, 3], strength: 3, pace: [1.03, 1.16], life: [18, 28], poise: 0.35, jumps: true, girth: [0.45, 0.42, 1.9], wind: 14 },
]
