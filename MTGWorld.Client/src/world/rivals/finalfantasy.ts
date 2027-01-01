import type { Rival } from '../mobs.ts'

export const FINALFANTASY: Rival[] = [
  { look: 'travelingChocobo', name: 'Traveling Chocobo', home: [4], strength: 3, pace: [1.08, 1.2], life: [16, 26], poise: 0.2, jumps: true, wind: 14, girth: [0.65, 1.15, 3.3] },
  { look: 'tonberry', name: 'Tonberry', home: [2], strength: 3, pace: [0.5, 0.64], life: [12, 20], poise: 0.5, wind: 30, girth: [0.7, 0.65, 2.6] },
  { look: 'deliveryMoogle', name: 'Delivery Moogle', home: [0], strength: 4, pace: [0.94, 1.1], life: [10, 18], poise: 0, jumps: true, girth: [0.7, 0.65, 3] },
  { look: 'iceFlan', name: 'Ice Flan', home: [1], strength: 2, pace: [0.55, 0.72], life: [24, 34], poise: 0.6, girth: [1, 0.85, 3.4] },
  { look: 'sandworm', name: 'Sandworm', home: [3], strength: 3, pace: [0.86, 1.02], life: [30, 40], poise: 0.7, grip: 5, girth: [0.95, 0.95, 4.6] },
]
