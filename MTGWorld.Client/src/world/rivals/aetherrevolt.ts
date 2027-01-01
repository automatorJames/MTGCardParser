import type { Rival } from '../mobs.ts'

export const AETHERREVOLT: Rival[] = [
  { look: 'walkingBallista', name: 'Walking Ballista', home: [8], strength: 1, pace: [0.8, 0.98], life: [22, 32], poise: 0.7, girth: [1.1, 0.75, 3.2] },
  { look: 'windingConstrictor', name: 'Winding Constrictor', home: [2, 4], strength: 4, pace: [0.94, 1.1], life: [20, 30], poise: 0.45, girth: [1.3, 1.4, 2.3] },
  { look: 'yahenniUndyingPartisan', name: 'Yahenni, Undying Partisan', home: [2], strength: 4, pace: [1.02, 1.16], life: [18, 28], poise: 0.35, jumps: true, girth: [0.5, 0.45, 2.4] },
  { look: 'sramSeniorEdificer', name: 'Sram, Senior Edificer', home: [0], strength: 2, pace: [0.78, 0.95], life: [16, 26], poise: 0.5, girth: [0.6, 0.5, 2] },
  { look: 'kariZevSkyshipRaider', name: 'Kari Zev, Skyship Raider', home: [3], strength: 4, pace: [1.02, 1.17], life: [14, 24], poise: 0.15, jumps: true, girth: [0.4, 0.38, 2.2] },
]
