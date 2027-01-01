import type { Rival } from '../mobs.ts'

export const BEYONDDEATH: Rival[] = [
  { look: 'heliodSunCrowned', name: 'Heliod, Sun-Crowned', home: [0], strength: 5, pace: [0.94, 1.08], life: [26, 36], poise: 0.55, girth: [0.55, 0.5, 2.2] },
  { look: 'thassasOracle', name: "Thassa's Oracle", home: [1], strength: 1, pace: [0.86, 1.02], life: [12, 20], poise: 0.1, girth: [0.5, 0.5, 1.9] },
  { look: 'anaxHardened', name: 'Anax, Hardened in the Forge', home: [3], strength: 4, pace: [1, 1.15], life: [20, 30], poise: 0.45, jumps: true, girth: [0.5, 0.5, 2.3] },
  { look: 'kroxaTitan', name: "Kroxa, Titan of Death's Hunger", home: [2, 3], strength: 3, pace: [0.66, 0.84], life: [30, 40], poise: 0.65, girth: [0.8, 0.7, 4.1] },
  { look: 'uroTitan', name: "Uro, Titan of Nature's Wrath", home: [1, 4], strength: 3, pace: [0.56, 0.74], life: [32, 40], poise: 0.8, girth: [1.3, 1.1, 3.6] },
]
