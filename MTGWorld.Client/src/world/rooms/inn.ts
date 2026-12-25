import { SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CAT, CHEST, FIRE, stockChest } from './cottage.ts'
import { furnished, type Furniture } from './plan.ts'

// The inn behind a town's second door: a fire, a bar, guests with something to tell, and two beds, one of them free.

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

/** What stands in the middle of the inn of each land (art/stores/lounge.ts), in the order of the lands. */
const LOUNGES: { name: string; tall: number; lines: string[] }[] = [
  { name: 'Tower of Teacups', tall: 2.7, lines: ['The washing-up. It\u2019s been let go a little.', 'You breathe in. It leans in. You breathe out, very carefully, somewhere else.', 'The record is forty. The record is also why there are only thirty cups.'] },
  { name: 'Bath', tall: 2, lines: ['\u201cOccupied!\u201d says the octopus. It has been occupied since the spring.', 'It\u2019s doing its back, its other back, and a crossword.', 'The duck gives you a look. The duck is staff.'] },
  { name: 'Supper', tall: 2, lines: ['It\u2019s laid every evening, by nobody, for nobody. Nobody is always very pleased.', 'You reach for a bun. A fork taps you on the knuckles.', 'The wine goes down. You don\u2019t ask where.'] },
  { name: 'Pie', tall: 1.8, lines: ['\u201cMore salt!\u201d says the cook, and goes back in.', 'It\u2019s a week\u2019s pie. It\u2019s last week\u2019s pie.', 'It feeds sixty, or the cook.'] },
  { name: 'Bear', tall: 1.6, lines: ['He took a bed for one night, in the fall. Nobody has liked to say.', 'You could shout. You think about what would happen next. You don\u2019t shout.', 'He says \u201csalmon\u201d in his sleep, quite clearly.'] },
  { name: 'Heap of Pillows', tall: 2.4, lines: ['The goat got to it first. The goat has got to it first every day.', 'There are eleven sorts of soft in there, and one hoof.', 'You\u2019re told that the bottom one belongs to a guest. You\u2019re told not to ask.'] },
  { name: 'Jug', tall: 2.5, lines: ['Hum something. No, slower. There: now you have a friend.', 'She takes the hat off for nobody. She hasn\u2019t the arms.', 'It used to hold the lemonade. It may still.'] },
  { name: 'Night Orchestra', tall: 2.2, lines: ['One copper, and it plays until morning. Two coppers, and it stops.', 'The monkey on the left is a beat behind. He says that the other one is a beat ahead.', 'It knows one tune. It\u2019s all of them.'] },
  { name: 'Soup Pot', tall: 2, lines: ['\u201cSOUP,\u201d says the first. \u201cSOUP,\u201d says the second. The third says \u201cSOUP?\u201d', 'They bring it round. They bring it round again. Nobody has told them about sitting down.', 'You take a bowl. Another bowl is there before you\u2019ve looked up.'] },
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
    { piece: 'inn nook', at: [13, 2.1], on: [12, 1, 13, 2], use: { name: 'Room Two', from: [13, 3.6], reach: 1.6, tall: 2.6, lines: ['Taken. Somebody has hung a boot on the curtain, and the boot says so.', 'Snoring, in two voices.', 'A hand comes out, feels about for the candle, and goes back in.'] } },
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
    const { id, region, name } = sim.town!, r = rng(5100 + id * 17), host = hostOf(sim), talk = [...GOSSIP], at: [number, number, number?][] = ([[2.4, 7.4, 0], [5, 7.4, Math.PI], [12.6, 6.3, Math.PI], [8.6, 4.4]] as [number, number, number?][]).map(([x, y, f]) => [X(x), y, f === undefined ? f : F(f)])
    const bar = room.sites.find(s => s.piece === 'inn bar')!, keeper = Object.assign(actor(sim, host.look, region, host.name, null, X(3.2), 2.3), { serves: bar, facing: Math.PI / 2, stays: Math.PI / 2 })
    return [keeper, ...townsfolk(r, (region + 2 + (id % 7)) % 9, name, 'the next town', 14).filter(o => o.size > 0.85).slice(0, at.length).map((one, i) => {
      const [x, y, facing] = at[i], who = actor(sim, 'villager', region, one.name, null, x, y), lines = [0, 1, 2].map(() => talk.splice(Math.floor(r() * talk.length), 1)[0])
      if (facing !== undefined) who.facing = who.stays = facing
      return Object.assign(who, { variant: one.variant, size: one.size, lines })
    })]
  },
}) })
