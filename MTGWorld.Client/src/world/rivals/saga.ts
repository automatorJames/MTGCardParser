import type { Rival } from '../mobs.ts'

export const SAGA: Rival[] = [
  { look: 'karn', name: 'Karn, Silver Golem', home: [8], strength: 5, pace: [0.62, 0.8], life: [30, 40], poise: 0.9, girth: [0.9, 0.6, 2.5] },
  { look: 'morphling', name: 'Morphling', home: [1], strength: 5, pace: [0.95, 1.12], life: [20, 30], poise: 0.3, girth: [1, 0.65, 2.2] },
  { look: 'skitteringSkirge', name: 'Skittering Skirge', home: [2], strength: 4, pace: [1.02, 1.18], life: [14, 24], poise: 0.15, jumps: true, girth: [0.75, 0.9, 1.9] },
  { look: 'goblinLackey', name: 'Goblin Lackey', home: [3], strength: 3, pace: [1.05, 1.2], life: [10, 18], poise: 0.05, girth: [0.4, 0.45, 1.9] },
  { look: 'bullHippo', name: 'Bull Hippo', home: [4], strength: 3, pace: [0.7, 0.98], life: [24, 36], poise: 0.8, girth: [0.6, 1.2, 2.2] },
]
