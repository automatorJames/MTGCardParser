import type { Rival } from '../mobs.ts'

export const AMONKHET: Rival[] = [
  { look: 'hazoretTheFervent', name: 'Hazoret the Fervent', home: [3], strength: 4, pace: [0.9, 1.06], life: [28, 38], poise: 0.7, girth: [0.5, 0.5, 3] },
  { look: 'glorybringer', name: 'Glorybringer', home: [3], strength: 5, pace: [0.94, 1.12], life: [30, 40], poise: 0.65, jumps: true, grip: 6, girth: [0.8, 1, 2.2] },
  { look: 'channelerInitiate', name: 'Channeler Initiate', home: [4], strength: 3, pace: [0.98, 1.12], life: [14, 22], poise: 0.15, girth: [0.38, 0.38, 1.6] },
  { look: 'hapatraVizierOfPoisons', name: 'Hapatra, Vizier of Poisons', home: [2, 4], strength: 4, pace: [0.8, 0.96], life: [18, 28], poise: 0.45, girth: [0.7, 0.7, 2.5] },
  { look: 'angelOfSanctions', name: 'Angel of Sanctions', home: [0], strength: 3, pace: [0.94, 1.1], life: [24, 34], poise: 0.45, jumps: true, girth: [0.5, 0.45, 2.4] },
]
