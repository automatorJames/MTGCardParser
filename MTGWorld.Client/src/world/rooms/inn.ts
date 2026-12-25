import { SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CAT, CHEST, FIRE, stockChest } from './cottage.ts'
import { furnished, type Furniture } from './plan.ts'

// The inn behind a town's second door: a fire, a bar, guests, and two beds, one of them free.

/** What a room is, in coins, as the server has it (InnModule.Room). */
export const ROOM_COSTS = 5
/** Asks for a room in the inn of the town one is in: the screen `inn` (ui/screens/inn.tsx) sees to the coins, and to the night. */
export function takeRoom(sim: Sim) { sim.wants.push({ kind: 'open', screen: 'inn', with: { town: sim.town?.name ?? 'the road', inn: innName(sim), region: sim.town?.region ?? 4, look: hostOf(sim).look, keeper: hostOf(sim).name } satisfies Room }) }
export interface Room { town: string; inn: string; region: number; look: string; keeper: string }

const NAMES = [
  ['The Second Shepherd', 'The Even Table', 'The Banner & Broth'], ['The Dry Sock', 'The Leaning Oar', 'The Tapped Island'], ['The Last Candle', 'The Polite Ghoul', 'The Quiet Neighbor'], ['The Burnt Pie', 'The Haste & Kettle', 'The Loud Mug'], ['The Hollow Log', 'The Snoring Bear', 'The Acorn & Moss'],
  ['The Odd Pillow', 'The Purple Goat', 'The Nearly There'], ['The Shady Side', 'The Flat Hat', 'The Water Jug'], ['The Loose Bolt', 'The Patched Roof', 'The Spare Chair'], ['The Standby', 'Bed Number Four', 'The Warm Socket'],
]
const HOSTS = ['Oswin', 'Bettany', 'Garrick', 'Marrow', 'Pomfrey', 'Tilda', 'Hob', 'Agnes']
const SURNAMES = ['Featherbed', 'Ladle', 'Warmpan', 'Crust', 'Lullaby', 'Barley']
export const innOf = (town: { id: number; region: number }): string => { const of = NAMES[town.region] ?? NAMES[4]; return of[town.id % of.length] }
export const innName = (sim: Sim): string => innOf(sim.town ?? { id: 0, region: 4 })
function hostOf(sim: Sim) { const id = sim.town?.id ?? 0; return { name: `${HOSTS[id % HOSTS.length]} ${SURNAMES[(id * 5 + 2) % SURNAMES.length]}`, look: id % 2 ? 'hostess' : 'host' } }


/** What stands in the middle of the inn of each land (art/stores/lounge.ts), in the order of the lands. */
const LOUNGES: { name: string; tall: number; lines: string[] }[] = [
  { name: 'Tower of Teacups', tall: 2.7, lines: ['All the inn\u2019s dirty cups, piled up in one tall tower.', 'You breathe in, and the tower of cups leans toward you. You step back.', 'The highest tower of cups they ever built here had forty. Then it fell.'] },
  { name: 'Bath', tall: 2, lines: ['An octopus is having a bath in the middle of the inn. \u201cOccupied!\u201d it says.', 'The octopus is washing with four sponges at once.', 'A rubber duck floats in the octopus\u2019s bath.'] },
  { name: 'Supper', tall: 2, lines: ['Supper has been laid for guests you can\u2019t see. The forks are moving by themselves.', 'You reach for a bun, and an invisible hand taps your fingers.', 'The wine in one of the glasses slowly goes down. Nobody is there.'] },
  { name: 'Pie', tall: 1.8, lines: ['The pie is so big that the cook has climbed inside it.', '\u201cIt needs more salt!\u201d says the cook from inside the pie.', 'This pie feeds sixty people, or one cook.'] },
  { name: 'Bear', tall: 1.6, lines: ['A bear is asleep in front of the fire. The inn lets him stay.', 'You decide not to wake the bear.', 'The bear says \u201csalmon\u201d in his sleep.'] },
  { name: 'Heap of Pillows', tall: 2.4, lines: ['A goat is lying on top of all the inn\u2019s pillows.', 'You count eleven pillows and one goat.', 'The innkeeper needs a pillow, but the goat won\u2019t move.'] },
  { name: 'Jug', tall: 2.5, lines: ['A snake in a jug, with a hat on. She sways when somebody hums.', 'You hum a tune, and the snake dances to it.', 'The snake wants to be asked before you touch her hat.'] },
  { name: 'Night Orchestra', tall: 2.2, lines: ['A music machine. It plays for one copper, and stops for two.', 'Two mechanical monkeys play the cymbals. One is always a little late.', 'The music machine only knows one song.'] },
  { name: 'Soup Pot', tall: 2, lines: ['Three robots are serving soup. They won\u2019t stop until everybody is full.', '\u201cSOUP,\u201d says a robot, and holds out a bowl.', 'You finish your soup. A robot fills the bowl again at once.'] },
]

export const innPlan = (region: number): string => `inn ${region}`
/** The inns of every other land are the other way round. */
export const inns = LOUNGES.map((lounge, region) => { const over = region % 2 === 1, X = (x: number) => (over ? 15 - x : x), F = (f: number) => (over ? Math.PI - f : f); return furnished({
  name: innPlan(region), size: [15, 11], title: innName,
  furniture: ([
    { piece: 'inn lounge', at: [7.5, 6.9], on: [6, 6, 8, 7], use: { name: lounge.name, from: [7.5, 8.7], reach: 2, tall: lounge.tall, lines: lounge.lines } },
    { piece: 'inn bar', at: [3.2, 3.4], on: [1, 3, 5, 3], use: { name: 'Bar', from: [3.2, 4.4], reach: 1.9, tall: 2, lines: [], act: sim => takeRoom(sim), prompt: sim => `Ask ${hostOf(sim).name} for a room` } },
    FIRE(7.5),
    { piece: 'inn nook', at: [11, 2.1], on: [10, 1, 11, 2], use: { name: 'Room One', from: [11, 3.6], reach: 1.7, tall: 2.6, lines: [], act: sim => takeRoom(sim), prompt: () => 'Take the room' } },
    { piece: 'inn nook', at: [13, 2.1], on: [12, 1, 13, 2], use: { name: 'Room Two', from: [13, 3.6], reach: 1.6, tall: 2.6, lines: ['This room is taken. Somebody has hung a boot on the curtain to say so.', 'You can hear two people snoring in there.', 'A hand comes out, feels about for the candle, and goes back in.'] } },
    { piece: 'inn table', at: [3.7, 7.4], on: [3, 7, 4, 7], use: { name: 'Table', from: [3.7, 6.2], reach: 1.5, tall: 1.3, lines: ['A game with no rules that anyone will admit to.', 'The rings on the wood overlap like a very long argument.'] } },
    { piece: 'inn table', at: [11.3, 6.3], on: [10, 6, 11, 6], use: { name: 'Table', from: [11.3, 7.5], reach: 1.6, tall: 1.3, lines: ['Soup of the day. It doesn\u2019t say which day.', 'Someone has built a house of cards. It has a better roof than the inn.'] } },
    CAT(9.35, 2.7),
    { ...CHEST(13, 8.6), use: { ...CHEST(13, 8.6, [11.5, 8.7]).use!, name: 'Lost and Found' } },
    { piece: 'barrel', at: [1.6, 9.4], on: [1, 9, 1, 9] },
    { piece: 'keptshelf', at: [1.75, 5.75], on: [1, 5, 2, 5], use: { name: 'Things That Turned Up', from: [1.75, 6.5], reach: 1.3, tall: 2.1, lines: [], act: sim => sim.wants.push({ kind: 'open', screen: 'keptshelf', with: { keeper: hostOf(sim).name, look: hostOf(sim).look } }), prompt: () => 'Look over the shelf' } },
  ] satisfies Furniture[]).map((f: Furniture) => (over && f.piece !== 'hearth' && f.piece !== 'inn lounge' ? { ...f, at: [X(f.at[0]), f.at[1]], on: [14 - f.on[2], f.on[1], 14 - f.on[0], f.on[3]], use: f.use && { ...f.use, from: [X(f.use.from[0]), f.use.from[1]] } } : f)),
  lamps: [{ x: 3.2, y: 3.8, up: 2, strong: 8 }, { x: 12, y: 4.2, up: 2, strong: 6 }, { x: 3.7, y: 7.6, up: 1.9, strong: 6 }, { x: 11.3, y: 6.5, up: 1.9, strong: 6 }, { x: 7.5, y: 7.9, up: 2.5, strong: 9 }].map(l => ({ ...l, x: X(l.x) })),
  finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); for (const y of [1, 2]) for (let x = 1; x < 6; x++) room.blocked[y * room.w + (over ? 14 - x : x)] = SOLID; stockChest(sim, room, door) },
  people(sim, room): Actor[] {
    const { id, region } = sim.town!, r = rng(5100 + id * 17), host = hostOf(sim), at: [number, number, number?][] = ([[2.4, 7.4, 0], [5, 7.4, Math.PI], [12.6, 6.3, Math.PI], [8.6, 4.4]] as [number, number, number?][]).map(([x, y, f]) => [X(x), y, f === undefined ? f : F(f)])
    const bar = room.sites.find(s => s.piece === 'inn bar')!, keeper = Object.assign(actor(sim, host.look, region, host.name, null, X(3.2), 2.3), { serves: bar, facing: Math.PI / 2, stays: Math.PI / 2 })
    return [keeper, ...townsfolk(r, (region + 2 + (id % 7)) % 9, 14).filter(o => o.size > 0.85).slice(0, at.length).map((one, i) => {
      const [x, y, facing] = at[i], who = actor(sim, 'villager', region, one.name, null, x, y)
      if (facing !== undefined) who.facing = who.stays = facing
      return Object.assign(who, { variant: one.variant, size: one.size })
    })]
  },
}) })
