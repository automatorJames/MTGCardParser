import type { Rival } from '../mobs.ts'

export const FATEREFORGED: Rival[] = [
  { look: 'monasteryMentor', name: 'Monastery Mentor', home: [0], strength: 3, pace: [1, 1.14], life: [16, 24], poise: 0.3, girth: [0.5, 0.5, 2.3] },
  { look: 'gurmagAngler', name: 'Gurmag Angler', home: [2], strength: 3, pace: [0.62, 0.8], life: [26, 36], poise: 0.8, girth: [1.4, 1.45, 2.9], grip: 7 },
  { look: 'tasigurTheGoldenFang', name: 'Tasigur, the Golden Fang', home: [2, 1, 4], strength: 3, pace: [0.6, 0.78], life: [20, 30], poise: 0.6, girth: [1.1, 1, 3.1], wind: 7 },
  { look: 'shamanOfTheGreatHunt', name: 'Shaman of the Great Hunt', home: [3, 4, 1], strength: 5, pace: [0.98, 1.14], life: [22, 32], poise: 0.6, girth: [0.95, 0.9, 2.8] },
  { look: 'torrentElemental', name: 'Torrent Elemental', home: [1, 2, 4], strength: 3, pace: [0.85, 1.05], life: [20, 32], poise: 0.5, jumps: true, girth: [1.15, 1.15, 3.3], grip: 6 },
]
