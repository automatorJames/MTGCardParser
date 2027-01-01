import type { Rival } from '../mobs.ts'

export const KALDHEIM: Rival[] = [
  { look: 'komaCosmosSerpent', name: 'Koma, Cosmos Serpent', home: [1, 4], strength: 3, pace: [0.62, 0.8], life: [30, 40], poise: 0.9, grip: 5, girth: [1.4, 1.4, 3.6] },
  { look: 'goldspanDragon', name: 'Goldspan Dragon', home: [3], strength: 5, pace: [0.98, 1.14], life: [26, 36], poise: 0.5, jumps: true, girth: [1, 1, 2.8], grip: 7 },
  { look: 'magdaBrazenOutlaw', name: 'Magda, Brazen Outlaw', home: [3], strength: 3, pace: [0.92, 1.08], life: [18, 28], poise: 0.45, girth: [1, 1.1, 2.9] },
  { look: 'draugrNecromancer', name: 'Draugr Necromancer', home: [2], strength: 2, pace: [0.72, 0.88], life: [18, 28], poise: 0.3, girth: [0.6, 0.5, 2.5] },
  { look: 'sarulfRealmEater', name: 'Sarulf, Realm Eater', home: [2, 4], strength: 3, pace: [1.02, 1.17], life: [26, 38], poise: 0.7, jumps: true, wind: 14, grip: 7, girth: [0.95, 1.2, 2.9] },
]
