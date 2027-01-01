import type { Rival } from '../mobs.ts'

export const BESIEGED: Rival[] = [
  { look: 'heroOfBladehold', name: 'Hero of Bladehold', home: [0], strength: 5, pace: [1.02, 1.15], life: [20, 30], poise: 0.45, jumps: true, girth: [0.5, 0.95, 2.5] },
  { look: 'blightsteelColossus', name: 'Blightsteel Colossus', home: [8], strength: 2, pace: [0.55, 0.73], life: [34, 40], poise: 0.95, girth: [1.1, 0.8, 2.8], wind: 14, grip: 5 },
  { look: 'consecratedSphinx', name: 'Consecrated Sphinx', home: [1], strength: 3, pace: [0.94, 1.1], life: [24, 34], poise: 0.4, jumps: true, girth: [0.7, 0.9, 2.3] },
  { look: 'phyrexianCrusader', name: 'Phyrexian Crusader', home: [2], strength: 4, pace: [0.96, 1.1], life: [16, 26], poise: 0.5, girth: [0.8, 0.7, 2.2], wind: 12 },
  { look: 'thrun', name: 'Thrun, the Last Troll', home: [4], strength: 3, pace: [0.74, 0.92], life: [26, 36], poise: 0.7, girth: [0.85, 0.85, 2.2], wind: 15 },
]
