import type { Rival } from '../mobs.ts'

export const FOUNDATIONS: Rival[] = [
  { look: 'bloodthirstyConqueror', name: 'Bloodthirsty Conqueror', home: [2], strength: 5, pace: [0.98, 1.12], life: [22, 32], poise: 0.45, jumps: true, girth: [0.55, 0.5, 2.6] },
  { look: 'kioraTheRisingTide', name: 'Kiora, the Rising Tide', home: [1], strength: 2, pace: [0.94, 1.1], life: [18, 28], poise: 0.3, girth: [0.5, 0.45, 2.4] },
  { look: 'twinflameTyrant', name: 'Twinflame Tyrant', home: [3], strength: 5, pace: [0.94, 1.08], life: [28, 38], poise: 0.6, jumps: true, girth: [0.95, 1.2, 3] },
  { look: 'lootExuberantExplorer', name: 'Loot, Exuberant Explorer', home: [4], strength: 3, pace: [1.05, 1.18], life: [10, 18], poise: 0.05, jumps: true, girth: [0.6, 0.5, 1.9] },
  { look: 'sireOfSevenDeaths', name: 'Sire of Seven Deaths', home: [8], strength: 2, pace: [0.6, 0.8], life: [32, 40], poise: 0.75, girth: [0.95, 0.95, 3.4] },
]
