import type { Rival } from '../mobs.ts'

export const CAVERNS: Rival[] = [
  { look: 'tishanasTidebinder', name: "Tishana's Tidebinder", home: [1], strength: 4, pace: [0.94, 1.1], life: [16, 25], poise: 0.25, jumps: true, girth: [0.5, 0.45, 2] },
  { look: 'theMycotyrant', name: 'The Mycotyrant', home: [2, 4], strength: 5, pace: [0.55, 0.72], life: [30, 40], poise: 0.85, girth: [1.3, 1.1, 2.6], grip: 6 },
  { look: 'bonehoardDracosaur', name: 'Bonehoard Dracosaur', home: [3], strength: 5, pace: [0.94, 1.1], life: [30, 40], poise: 0.7, jumps: true, girth: [1.1, 1.3, 2.9], wind: 12 },
  { look: 'amaliaBenavidesAguirre', name: 'Amalia Benavides Aguirre', home: [0, 2], strength: 3, pace: [0.95, 1.1], life: [14, 22], poise: 0.15, girth: [0.45, 0.45, 1.9] },
  { look: 'trumpetingCarnosaur', name: 'Trumpeting Carnosaur', home: [3], strength: 4, pace: [0.72, 0.94], life: [32, 40], poise: 0.85, girth: [1.05, 1.5, 3.2], wind: 14, grip: 6 },
]
