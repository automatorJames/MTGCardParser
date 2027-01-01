import type { Rival } from '../mobs.ts'

export const SHADOWS: Rival[] = [
  { look: 'rattlechains', name: 'Rattlechains', home: [1], strength: 5, pace: [1.02, 1.16], life: [14, 24], poise: 0.15, jumps: true, girth: [0.9, 0.8, 2.6] },
  { look: 'relentlessDead', name: 'Relentless Dead', home: [2], strength: 5, pace: [0.72, 0.9], life: [16, 26], poise: 0.45, wind: 24, girth: [0.6, 0.5, 2.3] },
  { look: 'tirelessTracker', name: 'Tireless Tracker', home: [4], strength: 4, pace: [1.0, 1.14], life: [18, 28], poise: 0.3, wind: 30, girth: [0.6, 0.6, 2] },
  { look: 'theGitrogMonster', name: 'The Gitrog Monster', home: [2, 4], strength: 3, pace: [0.66, 0.84], life: [32, 40], poise: 0.85, grip: 6, girth: [1.6, 1.7, 3.4] },
  { look: 'thrabenInspector', name: 'Thraben Inspector', home: [0], strength: 2, pace: [0.94, 1.08], life: [14, 22], poise: 0.25, girth: [0.6, 0.5, 2.3] },
]
