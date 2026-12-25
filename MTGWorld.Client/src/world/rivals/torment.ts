import type { Rival } from '../mobs.ts'

export const TORMENT: Rival[] = [
  { look: 'nantukoShade', name: 'Nantuko Shade', home: [2], strength: 5, pace: [0.96, 1.12], life: [20, 32], poise: 0.2, girth: [0.75, 0.65, 2.4] },
  { look: 'facelessButcher', name: 'Faceless Butcher', home: [2], strength: 4, pace: [1, 1.16], life: [22, 32], poise: 0.4, girth: [0.9, 0.85, 2.2] },
  { look: 'aquamoeba', name: 'Aquamoeba', home: [1], strength: 3, pace: [0.72, 0.94], life: [20, 32], poise: 0.6, girth: [0.9, 1.15, 2] },
  { look: 'grimLavamancer', name: 'Grim Lavamancer', home: [3], strength: 4, pace: [0.92, 1.08], life: [12, 20], poise: 0.1, girth: [0.7, 0.6, 2] },
  { look: 'baskingRootwalla', name: 'Basking Rootwalla', home: [4], strength: 3, pace: [1.05, 1.2], life: [12, 22], poise: 0.15, jumps: true, wind: 8, girth: [0.6, 0.95, 1.7] },
]
