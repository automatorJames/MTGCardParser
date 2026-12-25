import type { Rival } from '../mobs.ts'

export const INVASION: Rival[] = [
  { look: 'kangee', name: 'Kangee, Aerie Keeper', home: [0, 1], strength: 4, pace: [0.98, 1.12], life: [18, 28], poise: 0.2, jumps: true, girth: [0.5, 0.5, 2] },
  { look: 'blindSeer', name: 'Blind Seer', home: [1], strength: 2, pace: [0.82, 0.98], life: [18, 28], poise: 0.5, girth: [0.5, 0.45, 1.9] },
  { look: 'tsaboTavoc', name: 'Tsabo Tavoc', home: [2, 3], strength: 4, pace: [0.92, 1.08], life: [28, 38], poise: 0.6, girth: [0.8, 0.9, 2.3] },
  { look: 'rith', name: 'Rith, the Awakener', home: [0, 3, 4], strength: 5, pace: [0.86, 1.02], life: [32, 40], poise: 0.65, jumps: true, girth: [0.8, 1.2, 2.3] },
  { look: 'blurredMongoose', name: 'Blurred Mongoose', home: [4], strength: 4, pace: [1.08, 1.2], life: [12, 20], poise: 0.1, jumps: true, girth: [0.45, 1, 1.65] },
]
