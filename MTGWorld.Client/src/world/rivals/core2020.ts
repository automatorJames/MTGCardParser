import type { Rival } from '../mobs.ts'

export const CORE2020: Rival[] = [
  { look: 'sepharaSkysBlade', name: "Sephara, Sky's Blade", home: [0], strength: 4, pace: [1.0, 1.14], life: [26, 36], poise: 0.45, jumps: true, girth: [0.6, 0.6, 2.4] },
  { look: 'risenReef', name: 'Risen Reef', home: [1, 4], strength: 4, pace: [0.62, 0.8], life: [24, 34], poise: 0.75, girth: [1.1, 1.0, 2.9], grip: 6 },
  { look: 'rottingRegisaur', name: 'Rotting Regisaur', home: [2], strength: 4, pace: [0.94, 1.1], life: [28, 38], poise: 0.7, girth: [0.9, 1.4, 2.4], grip: 7 },
  { look: 'cavalierOfFlame', name: 'Cavalier of Flame', home: [3], strength: 4, pace: [1.04, 1.18], life: [24, 34], poise: 0.5, jumps: true, girth: [0.6, 0.9, 2.8] },
  { look: 'golosTirelessPilgrim', name: 'Golos, Tireless Pilgrim', home: [8], strength: 2, pace: [0.92, 1.06], life: [18, 28], poise: 0.4, girth: [0.45, 0.42, 2.4], wind: 30 },
]
