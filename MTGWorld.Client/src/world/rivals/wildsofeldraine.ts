import type { Rival } from '../mobs.ts'

export const WILDSOFELDRAINE: Rival[] = [
  { look: 'theGooseMother', name: 'The Goose Mother', home: [4, 1], strength: 3, pace: [0.94, 1.12], life: [26, 36], poise: 0.55, jumps: true, girth: [0.9, 1.1, 2.7] },
  { look: 'agathaOfTheVileCauldron', name: 'Agatha of the Vile Cauldron', home: [3, 4], strength: 2, pace: [0.82, 0.98], life: [16, 24], poise: 0.3, girth: [0.6, 0.7, 2] },
  { look: 'lordSkitterSewerKing', name: 'Lord Skitter, Sewer King', home: [2], strength: 4, pace: [0.8, 1], life: [24, 34], poise: 0.5, girth: [0.8, 1, 2.4] },
  { look: 'talionTheKindlyLord', name: 'Talion, the Kindly Lord', home: [1, 2], strength: 5, pace: [0.94, 1.1], life: [22, 32], poise: 0.3, jumps: true, girth: [0.7, 0.7, 2.5] },
  { look: 'goddricCloakedReveler', name: 'Goddric, Cloaked Reveler', home: [3], strength: 4, pace: [0.98, 1.14], life: [18, 28], poise: 0.35, girth: [0.45, 0.41, 2.1] },
]
