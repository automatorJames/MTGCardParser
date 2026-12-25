import { type Area, type Site, SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { type Furnished, furnished } from '../rooms/plan.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { type Keeper, KEEPERS, NAMES } from './keepers.ts'
import { type Layout, LAYOUTS } from './layouts.ts'

// The game stores of the five colors and of the land that has none: each land's is a building of its own kind, laid out in
// two ways, and no two towns of a land have one of the same colors. Elsewhere there is the plain card shop (rooms/cardshop.ts).

export const hasStore = (region: number): boolean => region in LAYOUTS

/** Which of its land's stores a town has: its number among the land's towns, the way it is laid out, its colors, and what it is called. */
export function storeOf(world: Area, town: Site): { nth: number; way: 0 | 1; tone: number; name: string } {
  const nth = Math.max(0, world.sites.filter(s => s.kind === 'town' && s.region === town.region).findIndex(s => s.id === town.id)), names = NAMES[town.region] ?? ['The Card Shop']
  return { nth, way: (nth % 2) as 0 | 1, tone: nth, name: names[nth % names.length] }
}

/** Who keeps the store of the town the player is in. */
export function keeperOf(sim: Sim): { name: string; look: string; lines: string[] } {
  const { nth, way } = storeOf(sim.world, sim.town!), k: Keeper = KEEPERS[sim.town!.region][way], first = k.first[(nth >> 1) % k.first.length]
  // The machines are named the other way about.
  return { name: k.family.startsWith('the ') || k.family === 'Attendant' ? `${first}${k.family === 'Attendant' ? '' : ` ${k.family}`}` : `${first} ${k.family}`, look: k.look, lines: k.lines }
}

const TALK = [
  ['I play four copies of every good card, so I draw them more often. I even brought four sandwiches.', 'I came twelfth out of twelve last week. This week there are thirteen of us!', 'I\u2019m saving up for a fourth copy. Four of a kind sell for more here, if you ever need the coins.', 'Always shake hands before a duel, and after it. In between, show no mercy.', 'I practice against myself. I\u2019m losing.', 'My mother made my playmat. It has my name on it, so that I don\u2019t lose it.'],
  ['I bid too fast last week and bought a boot. It\u2019s a good boot.', 'Don\u2019t scratch your nose at the auction. That\u2019s how I came to own three Merfolk.', 'My feet have been wet since spring. Worth it.', 'I always wait to bid until the very last moment. So does everyone. It gets very quiet.', 'Somebody\u2019s Island just floated by. A card, I mean.', 'When the shop rocks, hold on to your cards.'],
  ['You never saw me in here, all right? I\u2019m supposed to be at work.', 'I pawned my deck here. Now I\u2019m buying it back, one card at a time.', 'I wouldn\u2019t trust that raven. He told me I looked like four coins.', 'Check the cards in that tray for mistakes. The fakes always have something wrong with the picture.', 'I came in for a candle. I\u2019ve been here nine years.', 'That card\u2019s a fake, and so is that one. So is my mustache.'],
  ['I play red! I attack every turn! It works about half the time!', 'I haven\u2019t blocked since I was six.', 'Fast hands, warm hands. Ow, hands.', 'I threw an eleven against the keeper\u2019s dice once. Won a pack! I tell everyone.', 'If it isn\u2019t dead by turn four I go home and shout at a hill.', 'My deck\u2019s all mountains and one very nervous goblin.'],
  ['I swapped my lunch for a Llanowar Elves. I\u2019m hungry, but I\u2019m quick.', 'It took me an hour to climb up. The snail beat me.', 'I came up here for mushrooms. I\u2019m leaving with a Giant Spider. It was a good swap.', 'I\u2019m waiting for the keeper to find a bigger scale. My creature broke that one.', 'I can\u2019t swap my bear away. We\u2019ve won too many duels together.', 'Bring cards you don\u2019t need when you come here. Coins are no use up this tree.'],
  [], [], [],
  ['I put in a coin and got a coin. I think I\u2019m ahead.', 'The booth gave my best card a six out of ten. I\u2019d carried it without a sleeve.', 'I\u2019ve never seen anyone fill the machine, but it\u2019s always full.', 'I like shopping here. The machine never asks how my day was.', 'The machine called me a valued customer. Nobody\u2019s called me that in years.', 'I kicked the machine once. I\u2019ve apologized to it every day since.'],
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
