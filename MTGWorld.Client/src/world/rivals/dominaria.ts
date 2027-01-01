import type { Rival } from '../mobs.ts'

export const DOMINARIA: Rival[] = [
  { look: 'lyraDawnbringer', name: 'Lyra Dawnbringer', home: [0], strength: 5, pace: [1.0, 1.15], life: [26, 36], poise: 0.45, jumps: true, girth: [0.6, 0.6, 2.7] },
  { look: 'llanowarEnvoy', name: 'Llanowar Envoy', home: [4], strength: 1, pace: [1.04, 1.18], life: [12, 20], poise: 0.1, jumps: true, girth: [0.6, 0.6, 2.1] },
  { look: 'muldrothaTheGravetide', name: 'Muldrotha, the Gravetide', home: [1, 2, 4], strength: 2, pace: [0.56, 0.74], life: [32, 40], poise: 0.8, girth: [1.6, 1.5, 3.9], grip: 6 },
  { look: 'goblinChainwhirler', name: 'Goblin Chainwhirler', home: [3], strength: 4, pace: [1.04, 1.18], life: [14, 24], poise: 0.3, jumps: true, girth: [0.55, 0.6, 2.8] },
  { look: 'slimefootTheStowaway', name: 'Slimefoot, the Stowaway', home: [2, 4], strength: 4, pace: [0.62, 0.82], life: [22, 32], poise: 0.55, girth: [0.95, 0.75, 3.2] },
]
