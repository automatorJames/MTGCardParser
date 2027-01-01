import type { Rival } from '../mobs.ts'

export const GUILDS: Rival[] = [
  { look: 'arclightPhoenix', name: 'Arclight Phoenix', home: [3], strength: 5, pace: [1.06, 1.18], life: [16, 26], poise: 0.1, jumps: true, grip: 7, girth: [0.9, 0.9, 2.6] },
  { look: 'doomWhisperer', name: 'Doom Whisperer', home: [2], strength: 5, pace: [0.88, 1.04], life: [28, 40], poise: 0.55, jumps: true, grip: 7, girth: [0.8, 0.8, 3] },
  { look: 'aurelia', name: 'Aurelia, Exemplar of Justice', home: [0, 3], strength: 5, pace: [0.98, 1.14], life: [24, 34], poise: 0.45, jumps: true, girth: [0.8, 0.8, 3] },
  { look: 'emmara', name: 'Emmara, Soul of the Accord', home: [0, 4], strength: 2, pace: [0.92, 1.06], life: [14, 24], poise: 0.2, girth: [0.6, 0.5, 2.4] },
  { look: 'thiefOfSanity', name: 'Thief of Sanity', home: [1, 2], strength: 4, pace: [0.96, 1.12], life: [16, 26], poise: 0.15, jumps: true, girth: [0.8, 0.9, 2.8] },
]
