import type { Rival } from '../mobs.ts'

export const MAGIC2010: Rival[] = [
  { look: 'baneslayerAngel', name: 'Baneslayer Angel', home: [0], strength: 5, pace: [1.02, 1.16], life: [26, 36], poise: 0.5, jumps: true, girth: [0.55, 0.55, 2.5] },
  { look: 'merfolkSovereign', name: 'Merfolk Sovereign', home: [1], strength: 4, pace: [0.85, 1.02], life: [20, 30], poise: 0.35, girth: [0.95, 0.85, 2.3], grip: 6 },
  { look: 'vampireNocturnus', name: 'Vampire Nocturnus', home: [2], strength: 4, pace: [0.92, 1.08], life: [24, 34], poise: 0.45, girth: [0.6, 0.5, 2.4] },
  { look: 'goblinChieftain', name: 'Goblin Chieftain', home: [3], strength: 3, pace: [1.05, 1.18], life: [14, 22], poise: 0.2, jumps: true, girth: [0.6, 0.5, 2.2] },
  { look: 'masterOfTheWildHunt', name: 'Master of the Wild Hunt', home: [4], strength: 2, pace: [0.88, 1.04], life: [26, 36], poise: 0.55, girth: [0.85, 0.75, 2.4] },
]
