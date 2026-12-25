import type { Rival } from '../mobs.ts'

export const DARK: Rival[] = [
  { look: 'preacher', name: 'Preacher', home: [0], strength: 4, pace: [0.9, 1.06], life: [16, 26], poise: 0.25, girth: [0.6, 0.65, 2.2] },
  { look: 'leviathan', name: 'Leviathan', home: [1], strength: 2, pace: [0.52, 0.68], life: [34, 40], poise: 0.85, grip: 4, girth: [1.1, 1.3, 2.2] },
  { look: 'uncleIstvan', name: 'Uncle Istvan', home: [2], strength: 1, pace: [0.92, 1.08], life: [18, 28], poise: 0.35, girth: [0.5, 0.45, 1.9] },
  { look: 'ballLightning', name: 'Ball Lightning', home: [3], strength: 2, pace: [1.14, 1.2], life: [10, 14], poise: 0, jumps: true, wind: 3, grip: 5, girth: [0.6, 0.6, 1.9] },
  { look: 'elvesOfDeepShadow', name: 'Elves of Deep Shadow', home: [4], strength: 4, pace: [1.0, 1.15], life: [12, 20], poise: 0.05, jumps: true, girth: [0.5, 0.45, 1.8] },
]
