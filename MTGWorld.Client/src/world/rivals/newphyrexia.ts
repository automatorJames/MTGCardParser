import type { Rival } from '../mobs.ts'

export const NEWPHYREXIA: Rival[] = [
  { look: 'eleshNorn', name: 'Elesh Norn, Grand Cenobite', home: [0], strength: 5, pace: [0.82, 0.98], life: [30, 40], poise: 0.6, girth: [0.8, 0.7, 2.9] },
  { look: 'jinGitaxias', name: 'Jin-Gitaxias, Core Augur', home: [1], strength: 2, pace: [0.86, 1.02], life: [24, 34], poise: 0.45, girth: [1, 1.6, 2.7] },
  { look: 'sheoldred', name: 'Sheoldred, Whispering One', home: [2], strength: 5, pace: [0.74, 0.92], life: [30, 40], poise: 0.7, girth: [1.5, 1.7, 2.8], grip: 6 },
  { look: 'urabrask', name: 'Urabrask the Hidden', home: [3], strength: 4, pace: [1.04, 1.18], life: [24, 34], poise: 0.6, jumps: true, girth: [1.2, 1.4, 2.7] },
  { look: 'vorinclex', name: 'Vorinclex, Voice of Hunger', home: [4], strength: 3, pace: [0.9, 1.08], life: [32, 40], poise: 0.75, jumps: true, girth: [1.4, 1.4, 2.7] },
]
