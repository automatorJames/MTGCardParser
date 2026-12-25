import { SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CAT, CHEST, FIRE, stockChest } from './cottage.ts'
import { furnished } from './plan.ts'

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
  'A bed is five coins, and soup\u2019s included. You sleep till morning, and no robber can get at you.', 'Robbers are about after dark. They take coins, and cards that aren\u2019t in your deck. In here you\u2019re safe.', 'No shuffling after midnight, please. The walls are thin.', 'Boots off the bed and blades off the table, please. Otherwise make yourself at home.',
  'We had a dragon stay once. Lovely manners. The west wing burned down when it sneezed.', 'Breakfast is at sunrise. You\u2019ll smell it.', 'If you can\u2019t pay for a bed, you can sleep in the hay for nothing. It\u2019s good hay.', 'You look tired. Go to bed now, and it\u2019ll be morning before you know it.',
  'The cat was here before the inn was.', 'See the shelf by the wall? If a robber sells a card of yours, it turns up there, and you can buy it back.',
]
/** What the guests have heard: about the stores, the roads, and each other. */
const GOSSIP = [
  'The guild halls in the white lands pay extra for four copies of a card. I had three. Three!', 'In the blue lands they auction three cards a day. Don\u2019t scratch your nose, or you\u2019ve bought one.', 'The cellars in the black lands sell rares very cheap from a tray. About half of them are fakes.',
  'In the red lands you can throw dice against the keeper for a pack. My brother won one. He never stops telling us.', 'The shops in the green lands don\u2019t take coins. They only swap cards for cards.', 'In the colorless lands there\u2019s a machine that grades your cards. It pays well for a very clean one.',
  'Every shopkeeper pays extra for some kind of card. Ask them what sells, and bring them that.', 'What costs a fortune in one town is a bargain two towns on. My feet are how I know.', 'The shops have new cards every morning. It\u2019s worth a look before you set out.',
  'In every town there\u2019s one house with a card in its chest. I\u2019ve looked in so many chests that people hide theirs when I come.', 'A gate only opens when you beat its guardian in a duel. I tried asking nicely. It doesn\u2019t work.', 'If a creature chases you and you don\u2019t want a duel, keep running. I\u2019ve outrun a goblin. They tire quickly.', 'I snore. I\u2019m telling you now, so that it\u2019s not a surprise.',
  'Walk by day, that\u2019s my advice. After dark there are robbers on the roads. In town you\u2019re safe.', 'I\u2019ve had the same Forest in my first hand for a week. I\u2019ve given it a name.', 'Buy sleeves for your deck. Cards wear out as you play them, and a worn card is worth half as much.',
]

export const inn = furnished({
  name: 'inn', size: [15, 11], title: innName,
  furniture: [
    { piece: 'inn bar', at: [3.2, 3.4], on: [1, 3, 5, 3], use: { name: 'Bar', from: [3.2, 4.4], reach: 1.9, tall: 2, lines: [], act: sim => takeRoom(sim), prompt: sim => `Ask ${hostOf(sim).name} for a room` } },
    FIRE(7.5),
    { piece: 'inn nook', at: [11, 2.1], on: [10, 1, 11, 2], use: { name: 'Room One', from: [11, 3.6], reach: 1.7, tall: 2.6, lines: [], act: sim => takeRoom(sim), prompt: () => 'Take the room' } },
    { piece: 'inn nook', at: [13, 2.1], on: [12, 1, 13, 2], use: { name: 'Room Two', from: [13, 3.6], reach: 1.6, tall: 2.6, lines: ['This room is taken. Somebody has hung a boot on the curtain to say so.', 'You can hear two people snoring in there.', 'A hand comes out, feels about for the candle, and goes back in.'] } },
    { piece: 'inn table', at: [4, 7.4], on: [3, 7, 4, 7], use: { name: 'Table', from: [4, 6.2], reach: 1.5, tall: 1.3, lines: ['A game with no rules that anyone will admit to.', 'The rings on the wood overlap like a very long argument.'] } },
    { piece: 'inn table', at: [10.8, 7], on: [10, 6, 11, 7], use: { name: 'Table', from: [9.3, 6.4], reach: 1.9, tall: 1.3, lines: ['Soup of the day. It doesn\u2019t say which day.', 'Someone has built a house of cards. It has a better roof than the inn.'] } },
    CAT(9.35, 2.7),
    { ...CHEST(13, 8.6), use: { ...CHEST(13, 8.6, [11.5, 8.7]).use!, name: 'Lost and Found' } },
    { piece: 'barrel', at: [1.6, 9.4], on: [1, 9, 1, 9] },
    { piece: 'keptshelf', at: [1.75, 5.75], on: [1, 5, 2, 5], use: { name: 'Things That Turned Up', from: [1.75, 6.5], reach: 1.3, tall: 2.1, lines: [], act: sim => sim.wants.push({ kind: 'open', screen: 'keptshelf', with: { keeper: hostOf(sim).name, look: hostOf(sim).look } }), prompt: () => 'Look over the shelf' } },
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
