import type { Rival } from '../mobs.ts'

export const MAGIC2012: Rival[] = [
  { look: 'grandAbolisher', name: 'Grand Abolisher', home: [0], strength: 4, pace: [0.9, 1.05], life: [18, 28], poise: 0.6, girth: [0.6, 0.5, 2.4] },
  { look: 'phantasmalDragon', name: 'Phantasmal Dragon', home: [1], strength: 5, pace: [1, 1.14], life: [22, 32], poise: 0.05, jumps: true, girth: [0.8, 0.9, 2.6] },
  { look: 'bloodlordOfVaasgoth', name: 'Bloodlord of Vaasgoth', home: [2], strength: 4, pace: [0.94, 1.1], life: [22, 32], poise: 0.45, jumps: true, girth: [0.5, 0.45, 2.2] },
  { look: 'chandrasPhoenix', name: "Chandra's Phoenix", home: [3], strength: 5, pace: [1.05, 1.18], life: [14, 24], poise: 0.2, jumps: true, girth: [0.6, 0.6, 2.6] },
  { look: 'primordialHydra', name: 'Primordial Hydra', home: [4], strength: 3, pace: [0.56, 0.74], life: [32, 40], poise: 0.9, girth: [1.2, 1.1, 3.2], grip: 5 },
]
