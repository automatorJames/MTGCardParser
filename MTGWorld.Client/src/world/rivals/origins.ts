import type { Rival } from '../mobs.ts'

/** The five as they were before they ever left home: each row has the card's full name, of both its faces. */
export const ORIGINS: Rival[] = [
  { look: 'kytheonHeroOfAkros', name: 'Kytheon, Hero of Akros', home: [0], strength: 3, pace: [0.98, 1.12], life: [20, 30], poise: 0.45, girth: [0.45, 0.36, 2], wind: 12 },
  { look: 'jaceVrynsProdigy', name: "Jace, Vryn's Prodigy", home: [1], strength: 2, pace: [0.96, 1.1], life: [12, 20], poise: 0.05, jumps: true, girth: [0.5, 0.36, 2] },
  { look: 'lilianaHereticalHealer', name: 'Liliana, Heretical Healer', home: [2], strength: 3, pace: [0.86, 1.02], life: [18, 28], poise: 0.2, girth: [0.5, 0.45, 2] },
  { look: 'chandraFireOfKaladesh', name: 'Chandra, Fire of Kaladesh', home: [3], strength: 4, pace: [1.05, 1.18], life: [14, 24], poise: 0.1, jumps: true, girth: [0.5, 0.45, 1.8], grip: 7 },
  { look: 'nissaVastwoodSeer', name: 'Nissa, Vastwood Seer', home: [4], strength: 2, pace: [1, 1.14], life: [16, 26], poise: 0.25, jumps: true, girth: [0.45, 0.45, 2], wind: 13 },
]
