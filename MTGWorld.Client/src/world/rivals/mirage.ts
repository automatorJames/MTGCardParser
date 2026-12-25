import type { Rival } from '../mobs.ts'

export const MIRAGE: Rival[] = [
  { look: 'zebraUnicorn', name: 'Zebra Unicorn', home: [0, 4], strength: 3, pace: [1.04, 1.18], life: [16, 26], poise: 0.2, jumps: true, girth: [0.36, 0.82, 2] },
  { look: 'teferisImp', name: "Teferi's Imp", home: [1], strength: 3, pace: [1.06, 1.2], life: [12, 20], poise: 0.05, jumps: true, girth: [0.45, 0.75, 1.9] },
  { look: 'spiritOfTheNight', name: 'Spirit of the Night', home: [2], strength: 5, pace: [0.9, 1.06], life: [32, 40], poise: 0.7, jumps: true, girth: [0.95, 0.85, 2.5] },
  { look: 'freneticEfreet', name: 'Frenetic Efreet', home: [1, 3], strength: 4, pace: [1.04, 1.2], life: [14, 24], poise: 0, jumps: true, girth: [0.55, 0.55, 2.4] },
  { look: 'brushwagg', name: 'Brushwagg', home: [4], strength: 2, pace: [0.86, 1.06], life: [16, 26], poise: 0.5, girth: [0.95, 0.95, 2.1] },
]
