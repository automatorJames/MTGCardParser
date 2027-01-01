import type { Rival } from '../mobs.ts'

export const TIMESPIRAL: Rival[] = [
  { look: 'teferi', name: 'Teferi, Mage of Zhalfir', home: [1], strength: 4, pace: [0.95, 1.08], life: [20, 30], poise: 0.45, girth: [0.5, 0.45, 2.3] },
  { look: 'stuffyDoll', name: 'Stuffy Doll', home: [8], strength: 2, pace: [0.72, 0.88], life: [16, 26], poise: 0.9, girth: [0.8, 0.6, 2.6] },
  { look: 'norinTheWary', name: 'Norin the Wary', home: [3], strength: 3, pace: [1.06, 1.18], life: [12, 20], poise: 0.05, jumps: true, girth: [0.6, 0.45, 2.3], wind: 14 },
  { look: 'mangara', name: 'Mangara of Corondor', home: [0], strength: 4, pace: [0.9, 1.04], life: [16, 26], poise: 0.25, girth: [0.6, 0.5, 2.1] },
  { look: 'spectralForce', name: 'Spectral Force', home: [4], strength: 5, pace: [0.62, 0.8], life: [32, 40], poise: 0.9, girth: [1.35, 0.8, 3.7], grip: 7 },
]
