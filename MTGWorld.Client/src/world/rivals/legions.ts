import type { Rival } from '../mobs.ts'

export const LEGIONS: Rival[] = [
  { look: 'akroma', name: 'Akroma, Angel of Wrath', home: [0], strength: 5, pace: [1.06, 1.2], life: [30, 40], poise: 0.6, jumps: true, girth: [0.55, 0.55, 2.3] },
  { look: 'chromeshellCrab', name: 'Chromeshell Crab', home: [1], strength: 3, pace: [0.66, 0.84], life: [16, 28], poise: 0.6, girth: [1.1, 1.1, 1.7] },
  { look: 'phage', name: 'Phage the Untouchable', home: [2], strength: 5, pace: [0.98, 1.14], life: [24, 34], poise: 0.45, girth: [0.45, 0.45, 2.1] },
  { look: 'clickslither', name: 'Clickslither', home: [3], strength: 4, pace: [1.04, 1.18], life: [18, 28], poise: 0.25, jumps: true, girth: [0.75, 1, 2] },
  { look: 'krosanCloudscraper', name: 'Krosan Cloudscraper', home: [4], strength: 4, pace: [0.55, 0.72], life: [36, 40], poise: 0.95, wind: 14, grip: 5, girth: [1.15, 1.15, 2.8] },
]
