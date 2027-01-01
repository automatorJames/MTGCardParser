import type { Rival } from '../mobs.ts'

export const MIRRODIN: Rival[] = [
  { look: 'leoninAbunas', name: 'Leonin Abunas', home: [0], strength: 3, pace: [0.94, 1.1], life: [20, 30], poise: 0.4, girth: [0.5, 0.42, 2] },
  { look: 'broodstar', name: 'Broodstar', home: [1], strength: 5, pace: [0.72, 0.9], life: [28, 38], poise: 0.65, jumps: true, girth: [0.9, 1.1, 2.1] },
  { look: 'reiverDemon', name: 'Reiver Demon', home: [2], strength: 4, pace: [0.86, 1.02], life: [26, 36], poise: 0.55, jumps: true, girth: [0.6, 0.5, 2.2] },
  { look: 'glissaSunseeker', name: 'Glissa Sunseeker', home: [4], strength: 3, pace: [1.04, 1.18], life: [14, 24], poise: 0.15, jumps: true, girth: [0.45, 0.45, 1.6] },
  { look: 'platinumAngel', name: 'Platinum Angel', home: [8], strength: 3, pace: [0.94, 1.08], life: [26, 36], poise: 0.5, jumps: true, girth: [0.55, 0.45, 2.3] },
]
