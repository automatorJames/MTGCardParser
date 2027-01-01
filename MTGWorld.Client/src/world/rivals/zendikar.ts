import type { Rival } from '../mobs.ts'

export const ZENDIKAR: Rival[] = [
  { look: 'lotusCobra', name: 'Lotus Cobra', home: [4], strength: 4, pace: [0.9, 1.08], life: [14, 24], poise: 0.3, girth: [1, 0.95, 3.1] },
  { look: 'goblinGuide', name: 'Goblin Guide', home: [3], strength: 3, pace: [1.06, 1.18], life: [12, 20], poise: 0.1, jumps: true, girth: [0.65, 0.7, 2.1], wind: 14 },
  { look: 'vampireNighthawk', name: 'Vampire Nighthawk', home: [2], strength: 5, pace: [1, 1.14], life: [16, 26], poise: 0.3, jumps: true, girth: [0.75, 0.8, 3.2] },
  { look: 'emeriaAngel', name: 'Emeria Angel', home: [0], strength: 4, pace: [0.94, 1.1], life: [20, 30], poise: 0.35, jumps: true, girth: [0.7, 0.75, 3.1] },
  { look: 'lorthosTheTidemaker', name: 'Lorthos, the Tidemaker', home: [1], strength: 2, pace: [0.54, 0.72], life: [34, 40], poise: 0.9, girth: [1.7, 1.6, 4.3], grip: 6 },
]
