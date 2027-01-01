import type { Rival } from '../mobs.ts'

export const DRAGONSOFTARKIR: Rival[] = [
  { look: 'dragonlordOjutai', name: 'Dragonlord Ojutai', home: [0, 1], strength: 5, pace: [0.92, 1.08], life: [28, 38], poise: 0.5, jumps: true, girth: [0.8, 0.9, 2.4] },
  { look: 'dragonlordAtarka', name: 'Dragonlord Atarka', home: [3, 4], strength: 5, pace: [0.58, 0.77], life: [32, 40], poise: 0.8, jumps: true, grip: 6, girth: [1.1, 1.3, 2.3] },
  { look: 'dragonlordSilumgar', name: 'Dragonlord Silumgar', home: [1, 2], strength: 4, pace: [0.62, 0.8], life: [30, 40], poise: 0.65, jumps: true, girth: [0.95, 1.2, 2.3] },
  { look: 'thunderbreakRegent', name: 'Thunderbreak Regent', home: [3], strength: 5, pace: [1.04, 1.18], life: [24, 34], poise: 0.4, jumps: true, girth: [0.9, 1.1, 2.3] },
  { look: 'deathmistRaptor', name: 'Deathmist Raptor', home: [4], strength: 1, pace: [1.06, 1.18], life: [16, 26], poise: 0.3, jumps: true, girth: [0.6, 0.8, 2.3] },
]
