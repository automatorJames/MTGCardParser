import type { Rival } from '../mobs.ts'

export const KHANS: Rival[] = [
  { look: 'siegeRhino', name: 'Siege Rhino', home: [0, 2, 4], strength: 4, pace: [0.7, 0.9], life: [32, 40], poise: 0.95, girth: [1.4, 1.9, 3.6], grip: 5 },
  { look: 'mantisRider', name: 'Mantis Rider', home: [0, 1, 3], strength: 3, pace: [1.05, 1.18], life: [18, 28], poise: 0.25, jumps: true, girth: [0.8, 1.2, 3.6] },
  { look: 'monasterySwiftspear', name: 'Monastery Swiftspear', home: [3], strength: 3, pace: [1.08, 1.2], life: [10, 18], poise: 0.1, jumps: true, girth: [0.45, 0.42, 2.1], wind: 16 },
  { look: 'savageKnuckleblade', name: 'Savage Knuckleblade', home: [1, 3, 4], strength: 4, pace: [0.94, 1.1], life: [26, 36], poise: 0.7, jumps: true, girth: [1.05, 0.85, 3.4] },
  { look: 'zurgoHelmsmasher', name: 'Zurgo Helmsmasher', home: [0, 2, 3], strength: 2, pace: [0.92, 1.08], life: [24, 34], poise: 0.6, girth: [0.95, 0.65, 3] },
]
