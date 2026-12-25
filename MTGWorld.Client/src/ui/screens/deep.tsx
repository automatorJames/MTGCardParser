import { Door } from '../deep/Door.tsx'
import type { Screen } from './screen.ts'

/** What is nailed to the door of a dungeon (world/dungeons/door.ts). One may go in without cards too. */
export const deepDoor: Screen = { name: 'deep-door', component: Door, show: () => true }
