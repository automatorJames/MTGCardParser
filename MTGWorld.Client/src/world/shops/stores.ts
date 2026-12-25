import { type Area, type Site, SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { type Furnished, furnished } from '../rooms/plan.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { type Keeper, KEEPERS, NAMES } from './keepers.ts'
import { type Layout, LAYOUTS } from './layouts.ts'

// The game stores: each land's is a building of its own kind, laid out in two ways, and no two towns of a land have one of the same colors.

/** Whether a land's stores have a trade of their own past buying and selling (MTGWorld.Server/Shops): in no man's land they go by the book. */
export const ownWays = (region: number): boolean => region < 5 || region === 8

/** Which of its land's stores a town has: its number among the land's towns, the way it is laid out, its colors, and what it is called. */
export function storeOf(world: Area, town: Site): { nth: number; way: 0 | 1; tone: number; name: string } {
  const nth = Math.max(0, world.sites.filter(s => s.kind === 'town' && s.region === town.region).findIndex(s => s.id === town.id)), names = NAMES[town.region]
  return { nth, way: (nth % 2) as 0 | 1, tone: nth, name: names[nth % names.length] }
}

/** Who keeps the store of the town the player is in. */
export function keeperOf(sim: Sim): { name: string; look: string; lines: string[] } {
  const { nth, way } = storeOf(sim.world, sim.town!), k: Keeper = KEEPERS[sim.town!.region][way], first = k.first[(nth >> 1) % k.first.length]
  // The machines are named the other way about.
  return { name: k.family.startsWith('the ') || k.family === 'Attendant' ? `${first}${k.family === 'Attendant' ? '' : ` ${k.family}`}` : `${first} ${k.family}`, look: k.look, lines: k.lines }
}

const TALK = [
  ['Four copies. Always four. I even brought four sandwiches.', 'I\u2019m seeded twelfth of twelve. It\u2019s a seed! It could grow!', 'The judge smiled at me once. I\u2019ve kept the decklist.', 'Handshake first. Then no mercy. Then another handshake.', 'I practice in front of a mirror. The mirror\u2019s up two games.', 'My mother embroidered my sideboard.'],
  ['I bid on a boot last week. It\u2019s a good boot.', 'Don\u2019t scratch your nose in the front row. I own three Merfolk now.', 'My feet have been wet since spring. Worth it.', 'I wait for the last second. So does everyone. It gets very quiet.', 'Somebody\u2019s decklist just floated by. Sixty islands.', 'If the lamp swings, hold on to your hat and your hand.'],
  ['You didn\u2019t see me. I didn\u2019t see you. Nice hat, though.', 'I\u2019m only here to buy back my own deck.', 'Don\u2019t look the raven in the eye. He\u2019ll price you.', 'It\u2019s not stolen, it\u2019s pre-loved.', 'I came in for a candle. I\u2019ve been here nine years.', 'That one\u2019s fake. So is that one. So is my mustache.'],
  ['ATTACK! Sorry. Habit. Attack?', 'I haven\u2019t blocked since I was six.', 'Fast hands, warm hands. Ow, hands.', 'Rolled an eleven once. Told everyone. Told you now.', 'If it isn\u2019t dead by turn four I go home and shout at a hill.', 'My deck\u2019s all mountains and one very nervous goblin.'],
  ['I swapped my lunch for a Llanowar Elves. I\u2019m hungry, but I\u2019m quick.', 'It took me an hour to climb up. The snail beat me.', 'I\u2019m not lost. I\u2019m foraging.', 'You should see what comes to trade at night. Good manners. Too many eyes.', 'I never trade away a beast. We\u2019ve been through things.', 'Shh. The squirrel is appraising.'],
  ['I came in out of the wind in March. Is it still March?', 'She\u2019s knitting me a sideboard. Fifteen pockets.', 'My deck shrank in the wash. Forty cards. Now it\u2019s a draft deck.', 'Shh. Don\u2019t wake Duchess. She\u2019s holding up the table.', 'I play mittens-on. It\u2019s an honor thing.', 'Somebody\u2019s hat just went past the window. And somebody.'],
  ['I\u2019ve got sand in my sleeves, and I don\u2019t mean the shirt.', 'That bone moved. No? Good. Your turn.', 'I found a card out there. It was mine. I\u2019d dropped it going in.', 'It\u2019s cooler in here. It\u2019s the draft. Ha. I\u2019ve waited all day for that.', 'The camel has a better record than I do.', 'I came for the water. I stayed for the commons.'],
  ['The machine put me in with the artifacts. I was flattered.', 'I sat too near. It sorted my hat.', 'Set your watch by the train. Then set it again when it comes back.', 'I like a shop with a pulse. And a whistle.', 'My deck\u2019s all cogs. It wins one game in seven, and then it wins that one for an hour.', 'Wave to the driver. Go on. He pretends that he hasn\u2019t seen you.'],
  ['I put in a coin and got a coin. I think I\u2019m ahead.', 'Mine graded a six. The card, too.', 'I\u2019ve never seen anyone fill it. It\u2019s always full.', 'I like it. It never asks how my day was.', 'It called me \u201cvalued.\u201d Nobody\u2019s called me that in years.', 'I kicked it once. I\u2019ve written it four letters since.'],
]

/** Who is in: whoever keeps it, whoever helps, and those at the tables or looking about. The same people each time. */
function patrons({ keeper, hand, seats, about }: Layout) {
  return (sim: Sim, room: Area): Actor[] => {
    // They come from all over, so that none is out in the street as well.
    const { id, region } = sim.town!, r = rng(7000 + id * 13), people = townsfolk(r, (region + 1 + (id % 8)) % 9, sim.town!.name, 'the next town', 14).filter(o => o.size > 0.85), talk = [...TALK[region]]
    const counter = room.sites.find(s => s.act && s.piece !== undefined && s.id === 0)!, who = keeperOf(sim)
    const stand = (at: { x: number; y: number; facing?: number }, a: Actor) => { if (at.facing !== undefined) a.facing = a.stays = at.facing; return a }
    const kept = stand(keeper, Object.assign(actor(sim, who.look, region, who.name, null, keeper.x, keeper.y), { serves: counter }))
    const block = hand && room.sites.find(s => s.id === 1)
    const helped = hand && stand(hand, Object.assign(actor(sim, 'auctioneer', region, 'the Auctioneer', null, hand.x, hand.y), { serves: block }))
    if (helped) helped.name = `${people.pop()?.name.split(' ')[0] ?? 'Gull'} the Auctioneer`
    return [kept, ...(helped ? [helped] : []), ...[...seats, ...about].flatMap(at => {
      const one = people.shift()
      if (!one) return []
      const lines = [0, 1].flatMap(() => talk.splice(Math.floor(r() * talk.length), 1))
      return [stand(at, Object.assign(actor(sim, 'villager', region, one.name, null, at.x, at.y), { variant: one.variant, size: one.size, lines: [...lines, ...one.lines.slice(0, 1)] }))]
    })]
  }
}

export const planName = (region: number, way: number): string => `store ${region}/${way}`

/** All of them as plans. */
export const makeStores = (): Furnished[] => Object.entries(LAYOUTS).flatMap(([region, ways]) => ways.map((l, way) => furnished({
  name: planName(+region, way), size: l.size, furniture: l.furniture, lamps: l.lamps, people: patrons(l),
  title: sim => storeOf(sim.world, sim.town!).name,
  finish(sim, room) {
    room.seed = storeOf(sim.world, sim.town!).tone
    for (const [x0, y0, x1, y1] of l.shut) for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) room.blocked[y * room.w + x] = SOLID
  },
})))
