import type { Rival } from '../mobs.ts'

export const EXODUS: Rival[] = [
  { look: 'paladinEnVec', name: 'Paladin en-Vec', home: [0], strength: 4, pace: [0.96, 1.1], life: [20, 30], poise: 0.45, girth: [0.6, 0.5, 2.1] },
  { look: 'ertai', name: 'Ertai, Wizard Adept', home: [1], strength: 3, pace: [0.88, 1.05], life: [16, 26], poise: 0.05, girth: [0.55, 0.5, 2.1] },
  { look: 'carnophage', name: 'Carnophage', home: [2], strength: 4, pace: [1.04, 1.18], life: [14, 26], poise: 0.2, jumps: true, girth: [0.95, 1.1, 1.9] },
  { look: 'mirri', name: 'Mirri, Cat Warrior', home: [4], strength: 5, pace: [1.05, 1.18], life: [22, 32], poise: 0.25, jumps: true, girth: [0.8, 0.95, 2.1] },
  { look: 'workhorse', name: 'Workhorse', home: [8], strength: 3, pace: [0.74, 0.94], life: [28, 40], poise: 0.7, girth: [0.8, 0.62, 2.7] },
]
