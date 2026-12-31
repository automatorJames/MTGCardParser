import { lordOf } from '../../guardians/index.ts'
import type { Boss } from '../deep.ts'

/** The lord of a keep as whoever is at the end of it. What they say, play and are is a guardian's (guardians/keeps.ts); here is only what is said of them at the door. */
export const lordly = (land: number, about: string): Boss => { const g = lordOf(land); return { name: g.name, look: g.look, about, life: 20, size: 1, girth: [1, 1, 2.4], hail: '', beaten: '' } }
