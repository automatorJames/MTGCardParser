import type { Rival } from '../mobs.ts'

export const AVACYN: Rival[] = [
  { look: 'avacyn', name: 'Avacyn, Angel of Hope', home: [0], strength: 4, pace: [0.96, 1.12], life: [30, 40], poise: 0.8, jumps: true, girth: [0.8, 0.8, 3.4] },
  { look: 'griselbrand', name: 'Griselbrand', home: [2], strength: 2, pace: [0.72, 0.92], life: [32, 40], poise: 0.85, jumps: true, girth: [1.2, 1, 3.8], grip: 7 },
  { look: 'restorationAngel', name: 'Restoration Angel', home: [0], strength: 5, pace: [1, 1.14], life: [18, 28], poise: 0.3, jumps: true, girth: [0.8, 0.8, 3.3] },
  { look: 'craterhoofBehemoth', name: 'Craterhoof Behemoth', home: [4], strength: 4, pace: [0.58, 0.78], life: [32, 40], poise: 0.95, girth: [2, 2.2, 4.6], grip: 5 },
  { look: 'vexingDevil', name: 'Vexing Devil', home: [3], strength: 3, pace: [1.06, 1.18], life: [12, 20], poise: 0.15, jumps: true, girth: [1, 1.2, 2.6], wind: 12 },
]
