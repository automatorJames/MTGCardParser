import type { Rival } from '../mobs.ts'

export const MIDNIGHTHUNT: Rival[] = [
  { look: 'adeline', name: 'Adeline, Resplendent Cathar', home: [0], strength: 5, pace: [1.04, 1.18], life: [22, 32], poise: 0.5, jumps: true, girth: [0.55, 1.1, 2.7] },
  { look: 'triskaidekaphile', name: 'Triskaidekaphile', home: [1], strength: 1, pace: [0.86, 1.04], life: [13, 23], poise: 0.1, girth: [0.7, 0.55, 2.6] },
  { look: 'sigarda', name: 'Sigarda, Champion of Light', home: [0, 4], strength: 5, pace: [0.98, 1.12], life: [24, 34], poise: 0.4, jumps: true, girth: [0.8, 0.8, 3.1] },
  { look: 'bloodthirstyAdversary', name: 'Bloodthirsty Adversary', home: [3], strength: 2, pace: [1.02, 1.17], life: [16, 26], poise: 0.2, jumps: true, girth: [0.6, 0.6, 2.6] },
  { look: 'oldStickfingers', name: 'Old Stickfingers', home: [2, 4], strength: 3, pace: [0.68, 0.86], life: [26, 36], poise: 0.5, wind: 20, girth: [0.9, 0.9, 3.4] },
]
