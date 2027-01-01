import type { Rival } from '../mobs.ts'

export const FORGOTTENREALMS: Rival[] = [
  { look: 'tiamat', name: 'Tiamat', home: [0, 1, 2, 3, 4], strength: 3, pace: [0.62, 0.8], life: [34, 40], poise: 0.8, jumps: true, girth: [1, 1.25, 2.9], grip: 6 },
  { look: 'drizztDoUrden', name: "Drizzt Do'Urden", home: [4, 0], strength: 4, pace: [1.05, 1.18], life: [20, 30], poise: 0.3, jumps: true, girth: [0.85, 1.1, 1.9], wind: 14 },
  { look: 'xanatharGuildKingpin', name: 'Xanathar, Guild Kingpin', home: [1, 2], strength: 3, pace: [0.66, 0.86], life: [26, 36], poise: 0.5, jumps: true, girth: [1, 1, 2.6] },
  { look: 'theTarrasque', name: 'The Tarrasque', home: [4], strength: 3, pace: [0.58, 0.77], life: [34, 40], poise: 0.9, girth: [0.9, 1, 3.3], grip: 5 },
  { look: 'bruenorBattlehammer', name: 'Bruenor Battlehammer', home: [3, 0], strength: 2, pace: [0.86, 1.02], life: [22, 32], poise: 0.6, girth: [0.6, 0.5, 1.9] },
]
