import { SOLID } from '../area.ts'
import { DAY, hourAt } from '../day.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CAT, CHEST, FIRE, stockChest } from './cottage.ts'
import { furnished } from './plan.ts'

// The inn behind a town's second door: a fire, a bar, guests with something to tell, and two beds, one of them free.

/** The hour at which one is woken. */
export const WAKES = 7.2
/** What a room is, in coins, as the server has it (InnModule.Room). */
export const ROOM_COSTS = 5
/** Moves the clock on to the next morning. The sun comes up on the way, and whoever listens for the dawn hears it. */
export function sleepTillMorning(sim: Sim) { sim.time += (((WAKES - hourAt(sim.time) + 24) % 24 || 24) / 24) * DAY }
/** Asks for a room in the inn of the town one is in: the screen `inn` (ui/screens/inn.tsx) sees to the coins, and to the night. */
export function takeRoom(sim: Sim) { sim.wants.push({ kind: 'open', screen: 'inn', with: { town: sim.town?.name ?? 'the road', inn: innName(sim), region: sim.town?.region ?? 4, look: hostOf(sim).look, keeper: hostOf(sim).name } satisfies Room }) }
export interface Room { town: string; inn: string; region: number; look: string; keeper: string }

const NAMES = [
  ['The Second Shepherd', 'The Even Table', 'The Banner & Broth'], ['The Dry Sock', 'The Leaning Oar', 'The Tapped Island'], ['The Last Candle', 'The Polite Ghoul', 'The Quiet Neighbor'], ['The Burnt Pie', 'The Haste & Kettle', 'The Loud Mug'], ['The Hollow Log', 'The Snoring Bear', 'The Acorn & Moss'],
  ['The Odd Pillow', 'The Purple Goat', 'The Nearly There'], ['The Shady Side', 'The Flat Hat', 'The Water Jug'], ['The Loose Bolt', 'The Patched Roof', 'The Spare Chair'], ['The Standby', 'Bed Number Four', 'The Warm Socket'],
]
const HOSTS = ['Bettany', 'Oswin', 'Marrow', 'Tilda', 'Garrick', 'Pomfrey', 'Agnes', 'Hob']
const SURNAMES = ['Featherbed', 'Ladle', 'Warmpan', 'Crust', 'Lullaby', 'Barley']
export const innName = (sim: Sim): string => { const of = NAMES[sim.town?.region ?? 4] ?? NAMES[4]; return of[(sim.town?.id ?? 0) % of.length] }
function hostOf(sim: Sim) { const id = sim.town?.id ?? 0; return { name: `${HOSTS[id % HOSTS.length]} ${SURNAMES[(id * 5 + 2) % SURNAMES.length]}`, look: id % 2 ? 'hostess' : 'host' } }

/** Said over the bar, one after another. */
export const HOST_SAYS = [
  'Room\u2019s five coins. Soup\u2019s included. The soup includes most things.', 'If you hear knocking, it\u2019s the pipes. We haven\u2019t any pipes. Best not to answer.', 'No shuffling after midnight. People are trying to mulligan their dreams.', 'Boots off the bed, blades off the table, elbows wherever you like.',
  'We had a dragon stay once. Lovely manners. We don\u2019t have that wing anymore.', 'Breakfast is when you smell it.', 'If you can\u2019t pay, there\u2019s hay. It\u2019s good hay. It\u2019s had guests before.', 'You look like somebody who needs an early night and a second land.',
  'The cat was here before the inn was.', 'I don\u2019t gamble. I run an inn next to a road next to a forest. That\u2019s plenty.',
]
/** What the guests have heard: about the stores, the roads, and each other. */
const GOSSIP = [
  'The guild halls out in the white lands pay best for four of a kind. I had three. Three!', 'In the blue lands they put cards on the block, three a day. Don\u2019t sneeze.', 'There\u2019s a cellar in the black lands with a tray of beauties for next to nothing. Half of them are next to nothing.',
  'Up in the red lands you can throw dice for a pack. My brother won one. He\u2019s been insufferable.', 'The tree people won\u2019t take coins. I offered twelve. They offered me an acorn.', 'There\u2019s a machine in the middle that tells you what your card is. It told me what I am, too.',
  'Every keeper\u2019s after something. Walls, or red cards, or things that start with S. Ask, and bring it to them.', 'What costs a fortune in one town is a bargain two towns on. My feet are how I know.', 'The shelves are new every morning. So am I, if the soup was all right.',
  'Somebody hides a card in a chest in every town. One house, one chest. I\u2019ve been slapped nine times.', 'They say the gates only open for whoever beats the guard. I tried asking nicely.', 'I met a goblin on the road who wanted to play for keeps. I kept walking.', 'I snore. I\u2019m telling you now, so that it\u2019s not a surprise.',
  'You want to walk by day. The road\u2019s the same at night, but it\u2019s less honest.', 'I\u2019ve been drawing the same land every game for a year. I\u2019ve named it.', 'That one by the fire hasn\u2019t moved since spring. The mug has, though.',
]

export const inn = furnished({
  name: 'inn', size: [15, 11], title: innName,
  furniture: [
    { piece: 'inn bar', at: [3.2, 3.4], on: [1, 3, 5, 3], use: { name: 'Bar', from: [3.2, 4.4], reach: 1.9, tall: 2, lines: [], act: sim => takeRoom(sim), prompt: sim => `Ask ${hostOf(sim).name} for a room` } },
    FIRE(7.5),
    { piece: 'inn nook', at: [11, 2.1], on: [10, 1, 11, 2], use: { name: 'Room One', from: [11, 3.6], reach: 1.7, tall: 2.6, lines: [], act: sim => takeRoom(sim), prompt: () => 'Take the room' } },
    { piece: 'inn nook', at: [13, 2.1], on: [12, 1, 13, 2], use: { name: 'Room Two', from: [13, 3.6], reach: 1.6, tall: 2.6, lines: ['Taken. Somebody has hung a boot on the curtain, and the boot says so.', 'Snoring, in two voices.', 'A hand comes out, feels about for the candle, and goes back in.'] } },
    { piece: 'inn table', at: [4, 7.4], on: [3, 7, 4, 7], use: { name: 'Table', from: [4, 6.2], reach: 1.5, tall: 1.3, lines: ['A game with no rules that anyone will admit to.', 'The rings on the wood overlap like a very long argument.'] } },
    { piece: 'inn table', at: [10.8, 7], on: [10, 6, 11, 7], use: { name: 'Table', from: [9.3, 6.4], reach: 1.9, tall: 1.3, lines: ['Soup of the day. It doesn\u2019t say which day.', 'Someone has built a house of cards. It has a better roof than the inn.'] } },
    CAT(9.35, 2.7),
    { ...CHEST(13, 8.6), use: { ...CHEST(13, 8.6, [11.5, 8.7]).use!, name: 'Lost and Found' } },
    { piece: 'barrel', at: [1.6, 9.4], on: [1, 9, 1, 9] },
  ],
  lamps: [{ x: 3.2, y: 3.8, up: 2, strong: 8 }, { x: 12, y: 4.2, up: 2, strong: 6 }, { x: 4, y: 7.6, up: 1.9, strong: 7 }, { x: 10.8, y: 7.2, up: 1.9, strong: 7 }],
  finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); for (const y of [1, 2]) for (let x = 1; x < 6; x++) room.blocked[y * room.w + x] = SOLID; stockChest(sim, room, door) },
  people(sim, room): Actor[] {
    const { id, region, name } = sim.town!, r = rng(5100 + id * 17), host = hostOf(sim), talk = [...GOSSIP], at: [number, number, number?][] = [[2.7, 7.4, 0], [5.3, 7.4, Math.PI], [12.1, 7, Math.PI], [8.6, 4.3]]
    const bar = room.sites.find(s => s.piece === 'inn bar')!, keeper = Object.assign(actor(sim, host.look, region, host.name, null, 3.2, 2.3), { serves: bar, facing: Math.PI / 2, stays: Math.PI / 2 })
    return [keeper, ...townsfolk(r, (region + 2 + (id % 7)) % 9, name, 'the next town', 14).filter(o => o.size > 0.85).slice(0, at.length).map((one, i) => {
      const [x, y, facing] = at[i], who = actor(sim, 'villager', region, one.name, null, x, y), lines = [0, 1, 2].map(() => talk.splice(Math.floor(r() * talk.length), 1)[0])
      if (facing !== undefined) who.facing = who.stays = facing
      return Object.assign(who, { variant: one.variant, size: one.size, lines })
    })]
  },
})
