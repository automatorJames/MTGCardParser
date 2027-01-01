import type { Rival } from '../mobs.ts'

export const ELDRAINE: Rival[] = [
  { look: 'gildedGoose', name: 'Gilded Goose', home: [4], strength: 3, pace: [1, 1.16], life: [10, 18], poise: 0.05, jumps: true, girth: [0.6, 0.6, 1.8] },
  { look: 'questingBeast', name: 'Questing Beast', home: [4], strength: 5, pace: [1.04, 1.18], life: [26, 36], poise: 0.6, jumps: true, girth: [0.8, 1, 2.6] },
  { look: 'emryLurkerOfTheLoch', name: 'Emry, Lurker of the Loch', home: [1], strength: 1, pace: [0.84, 1.02], life: [14, 22], poise: 0.15, girth: [0.7, 0.7, 1.8] },
  { look: 'syrKonradTheGrim', name: 'Syr Konrad, the Grim', home: [2], strength: 5, pace: [0.94, 1.1], life: [24, 34], poise: 0.5, jumps: true, girth: [0.5, 0.9, 2.6] },
  { look: 'gingerbrute', name: 'Gingerbrute', home: [8], strength: 1, pace: [1.1, 1.2], life: [10, 16], poise: 0.05, jumps: true, girth: [0.5, 0.5, 2.2], wind: 16 },
]
