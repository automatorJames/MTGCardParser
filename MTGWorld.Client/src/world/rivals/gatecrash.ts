import type { Rival } from '../mobs.ts'

export const GATECRASH: Rival[] = [
  { look: 'borosReckoner', name: 'Boros Reckoner', home: [0, 3], strength: 5, pace: [0.94, 1.1], life: [22, 32], poise: 0.6, girth: [0.95, 0.6, 3.1] },
  { look: 'obzedat', name: 'Obzedat, Ghost Council', home: [0, 2], strength: 4, pace: [0.72, 0.9], life: [26, 36], poise: 0.4, jumps: true, girth: [1.55, 1.25, 3.1] },
  { look: 'primeSpeakerZegana', name: 'Prime Speaker Zegana', home: [1, 4], strength: 3, pace: [0.86, 1.02], life: [18, 28], poise: 0.3, girth: [0.6, 0.6, 2.9] },
  { look: 'ghorClanRampager', name: 'Ghor-Clan Rampager', home: [3, 4], strength: 2, pace: [1.0, 1.14], life: [26, 36], poise: 0.75, grip: 6, girth: [1.25, 1.1, 3.4] },
  { look: 'duskmantleSeer', name: 'Duskmantle Seer', home: [1, 2], strength: 3, pace: [0.92, 1.06], life: [18, 28], poise: 0.25, jumps: true, girth: [0.55, 0.55, 3] },
]
