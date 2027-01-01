import { KEPT_BY } from '../../world/crowd.ts'
import { type Build, dress } from '../characters.ts'
import { nature, natureOf, type Nature } from '../people/folk.ts'
import { hex } from '../pixels.ts'
import type { LookArt } from './index.ts'

/** Clothes over what somebody is by nature (people/folk.ts). */
const clad = (is: Nature, body: string, trim: string, legs: string, more: Partial<Build> = {}): Build => ({ ...is, body: hex(body), trim: hex(trim), legs: hex(legs), head: 'folk', ...more })
/** One of those who keep a store: who they are is in world/crowd.ts, and seed is which of the many such. */
const keeper = (look: string, seed: number, body: string, trim: string, legs: string, more: Partial<Build> = {}): LookArt => ({ look, dressed: () => clad(nature(KEPT_BY[look], seed), body, trim, legs, more) })

/** Those who keep the stores (world/shops/keepers.ts). Who is dressed by hand altogether isn't human. */
export const KEEPERS: LookArt[] = [
  keeper('guildmaster', 1, '#f4ecd6', '#d9a83a', '#8a7a5a', { robe: true, locks: 'swept', beard: true, whiskers: 0, hair: hex('#7d5434'), cape: hex('#2f5fa8'), hold: 'staff' }),
  // Of the hair one sees nothing: it is the color of the helmet.
  keeper('steward', 2, '#cfd5de', '#e2b33c', '#8d94a3', { head: 'helm', hair: hex('#e2b33c'), beard: false, cape: hex('#a83a48'), wide: 1 }),
  { look: 'tidekeeper', dressed: () => dress('#6fc3b2', '#e0604a', '#f0ead8', '#2f73c0', '#2b3f66', 'fin', { apron: hex('#e8c23a') }) },
  keeper('gondolier', 4, '#f6f2ea', '#2f5fa8', '#24304a', { locks: 'short', beard: true, whiskers: 1, cut: 'stripes', hat: 'brim', hatColor: hex('#e8d49a'), hold: 'staff' }),
  { look: 'auctioneer', dressed: () => dress('#8fd0c0', '#2f5f8e', '#24406a', '#e8c86a', '#1d2c48', 'fin', { cape: hex('#7a2f4a'), hold: 'club' }) },
  keeper('pawnbroker', 6, '#3a2f44', '#c8a24a', '#241c2c', { skin: hex('#f8dcc4'), hair: hex('#2e211a'), locks: 'rim', beard: true, whiskers: 3, cut: 'vest', cape: hex('#1f1828') }),
  keeper('widower', 7, '#221a2a', '#a07fd0', '#1a141f', { head: 'hood', skin: hex('#f4d0b0'), hair: hex('#7a7274'), locks: 'swept', beard: true, whiskers: 2, robe: true, cape: hex('#2f2440'), hold: 'cane' }),
  keeper('smith', 8, '#8a3a24', '#ffb347', '#3a2a28', { hair: hex('#9c4a22'), locks: 'long', beard: true, whiskers: 2, apron: hex('#4a3630'), wide: 2, hold: 'club' }),
  { look: 'goblinsmith', dressed: () => dress('#8fbe4a', '#8fbe4a', '#5a4a44', '#e0a040', '#3a2c28', 'ears', { short: 4, wide: 1, apron: hex('#8a4a2c'), hold: 'club' }) },
  keeper('treekeeper', 10, '#5f8f3a', '#e8d98a', '#6a5230', { hair: hex('#8f6a42'), robe: true, locks: 'curly', hat: 'feather', hatColor: hex('#3f6a2a'), pack: true }),
  keeper('forester', 11, '#6a5a34', '#9aba5a', '#4a3a24', { locks: 'short', beard: true, whiskers: 1, hat: 'hood', hatColor: hex('#4a7a34'), cape: hex('#3a5f2a'), hold: 'staff', wide: 1 }),
  { look: 'attendant', dressed: () => dress('#b8c0cc', '#e8edf2', '#e8edf2', '#4ad0c0', '#7a828e', 'helm', { wide: 1 }) },
  keeper('mechanic', 13, '#d8803a', '#f0e6d0', '#d8803a', { locks: 'crop', beard: true, whiskers: 1, hat: 'cap', hatColor: hex('#4ab0a8'), cut: 'vest', wide: 1 }),
  keeper('knitter', 14, '#b0609c', '#f0c070', '#6a4a6a', { hair: hex('#6a4630'), locks: 'rim', beard: true, whiskers: 3, apron: hex('#f0e6d8'), cut: 'stripes', wide: 1 }),
  keeper('winder', 15, '#4f8f9c', '#f0e0c0', '#5a4a44', { hair: hex('#9c4a22'), locks: 'short', beard: true, whiskers: 1, cut: 'stripes', hat: 'cap', hatColor: hex('#c8563f'), wide: 1 }),
  keeper('digger', 16, '#d8c08a', '#3f8f8c', '#8a6a4a', { locks: 'tail', beard: false, hat: 'brim', hatColor: hex('#c8a870'), cut: 'vest', pack: true }),
  keeper('waterman', 17, '#7ab0b0', '#f0e0b0', '#a88a5a', { skin: hex('#deac82'), hair: hex('#8d8078'), locks: 'none', beard: true, whiskers: 2, hat: 'brim', hatColor: hex('#e8d49a') }),
  keeper('postmaster', 18, '#3f5f54', '#e0b050', '#2f3a38', { locks: 'fringe', beard: false, hat: 'cap', hatColor: hex('#2f4a44'), cut: 'vest' }),
  keeper('sorterman', 19, '#b8703a', '#f0d890', '#3f3a34', { locks: 'crop', beard: true, whiskers: 2, hair: hex('#4a423e'), apron: hex('#5a4a3a'), hat: 'cap', hatColor: hex('#8a3f34'), wide: 1 }),
]

/** Those who have a post in every town, and are somebody else in each: by what they are, a slash, and the number that says who (world/people.ts, posted). */
const post = (dressed: (is: Nature) => Build) => (variant: string): LookArt => ({ look: variant, dressed: () => dressed(natureOf(0, Number(variant))) })
export const POSTS: Record<string, (variant: string) => LookArt> = {
  host: post(is => clad(is, '#7a4a34', '#f0e0b0', '#4a3a30', { apron: hex('#f0e6d0'), wide: is.sex === 'f' ? 1 : 2, skirt: is.sex === 'f' })),
  // Those who keep the gates at night.
  watch: post(is => clad(is, '#3a4664', '#e8c25a', '#2a2f44', { locks: is.locks === 'afro' ? 'crop' : is.locks, hat: 'cap', hatColor: hex('#2a3350'), cape: hex('#26304e'), hold: 'staff', wide: is.sex === 'f' ? 0 : 1 })),
  crier: post(is => clad(is, '#b8322e', '#e5c65a', '#3a3350', { locks: is.locks === 'afro' ? 'crop' : is.locks, hat: 'feather', hatColor: hex('#8a2a2c'), cape: hex('#7a1f28'), cut: 'sash', wide: is.sex === 'f' ? 0 : 1 })),
}
