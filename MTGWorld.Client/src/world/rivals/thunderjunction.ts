import type { Rival } from '../mobs.ts'

export const THUNDERJUNCTION: Rival[] = [
  { look: 'slickshotShowOff', name: 'Slickshot Show-Off', home: [3], strength: 4, pace: [1.06, 1.19], life: [12, 20], poise: 0.05, jumps: true, girth: [0.6, 0.6, 2], wind: 11 },
  { look: 'tinybonesPickpocket', name: 'Tinybones, the Pickpocket', home: [2], strength: 2, pace: [1.05, 1.18], life: [10, 16], poise: 0, jumps: true, girth: [0.4, 0.4, 1.7], wind: 12 },
  { look: 'bristlyBill', name: 'Bristly Bill, Spine Sower', home: [4], strength: 4, pace: [0.78, 0.94], life: [20, 32], poise: 0.5, girth: [0.6, 0.5, 2.6] },
  { look: 'kaervekPunisher', name: 'Kaervek, the Punisher', home: [2], strength: 3, pace: [0.94, 1.1], life: [18, 28], poise: 0.3, girth: [0.5, 0.42, 2.2] },
  { look: 'bonnyPall', name: 'Bonny Pall, Clearcutter', home: [4, 1], strength: 3, pace: [0.58, 0.76], life: [30, 40], poise: 0.8, girth: [1.3, 1.3, 3.4], grip: 6 },
]
