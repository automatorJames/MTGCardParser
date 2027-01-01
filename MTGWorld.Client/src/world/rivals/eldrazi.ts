import type { Rival } from '../mobs.ts'

export const ELDRAZI: Rival[] = [
  { look: 'emrakul', name: 'Emrakul, the Aeons Torn', home: [8], strength: 2, pace: [0.6, 0.78], life: [32, 40], poise: 0.9, jumps: true, girth: [1.2, 1.2, 3.6], grip: 6 },
  { look: 'kozilek', name: 'Kozilek, Butcher of Truth', home: [8], strength: 2, pace: [0.56, 0.74], life: [32, 40], poise: 0.85, girth: [1.2, 1, 3.6], grip: 6 },
  { look: 'ulamog', name: 'Ulamog, the Infinite Gyre', home: [8], strength: 1, pace: [0.6, 0.8], life: [32, 40], poise: 0.85, girth: [1, 1, 3.4], grip: 6 },
  { look: 'wallOfOmens', name: 'Wall of Omens', home: [0], strength: 4, pace: [0.5, 0.62], life: [26, 36], poise: 0.8, girth: [1.4, 0.6, 2.9] },
  { look: 'vengevine', name: 'Vengevine', home: [4], strength: 5, pace: [1.05, 1.19], life: [20, 30], poise: 0.35, jumps: true, wind: 11, girth: [1.1, 1.3, 2.4] },
]
