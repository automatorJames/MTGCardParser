import type { Rival } from '../mobs.ts'

export const ELDRITCHMOON: Rival[] = [
  { look: 'emrakulThePromisedEnd', name: 'Emrakul, the Promised End', home: [8], strength: 2, pace: [0.58, 0.76], life: [34, 40], poise: 0.9, jumps: true, girth: [1.2, 1.1, 3.6], grip: 6 },
  { look: 'ishkanahGrafwidow', name: 'Ishkanah, Grafwidow', home: [4], strength: 2, pace: [0.86, 1.04], life: [26, 36], poise: 0.6, jumps: true, girth: [1.3, 1.3, 2.3], grip: 7 },
  { look: 'spellQueller', name: 'Spell Queller', home: [0, 1], strength: 5, pace: [0.94, 1.12], life: [18, 28], poise: 0.2, jumps: true, girth: [0.7, 0.7, 2.4] },
  { look: 'thaliaHereticCathar', name: 'Thalia, Heretic Cathar', home: [0], strength: 5, pace: [1, 1.15], life: [18, 28], poise: 0.35, girth: [0.5, 0.45, 1.9], wind: 11 },
  { look: 'hauntedDead', name: 'Haunted Dead', home: [2], strength: 3, pace: [0.72, 0.9], life: [14, 22], poise: 0.25, girth: [0.8, 0.8, 1.9] },
]
