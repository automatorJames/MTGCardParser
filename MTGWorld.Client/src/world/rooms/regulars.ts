import type { Area, Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { say } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'

// Those who sit at the tables of a card shop and play for ante. (They had a hall of their own once, by which their games are still known to the server and in old deeds: hall/<town>/<chair>/<day>.) Each will leave off their game for one with the player, once a day.

/** What sort of player one is, by the name their deck goes by at the game's server (HallPlayers.cs), and what they say: as they ask, and once they have had their game for the day. */
export interface Regular { name: string; strength: number; asks: string; done: string }
export const REGULARS: readonly Regular[] = [
  { name: 'Goblin\u2019s Nephew', strength: 2, asks: 'You! Duel me! My uncle is a goblin, and he taught me everything I know. It\u2019s mostly attacking.', done: 'Not again today! I have to go and tell my uncle how it went. Come back tomorrow.' },
  { name: 'Patient Angler', strength: 2, asks: 'I fish, and I play a blue deck. Both are mostly waiting. Do you have time for a duel?', done: 'One duel a day is enough for me. I\u2019m going fishing. Come back tomorrow.' },
  { name: 'Sunday Knight', strength: 2, asks: 'I challenge you to a duel! Was that right? I\u2019m only a knight on Sundays.', done: 'My vows say one duel a day. I wrote them myself. Come back tomorrow.' },
  { name: 'Night-Shift Baker', strength: 2, asks: 'A duel? Gladly. I\u2019ve been up baking since two in the morning, so forgive me if I yawn.', done: 'That was my duel for today. I\u2019m off to bed, I bake at night. Come back tomorrow.' },
  { name: 'Keeper of Large Pets', strength: 2, asks: 'My deck is all big animals. Bears, spiders, a wurm. Would you like to duel them?', done: 'My animals are worn out for today. Come back tomorrow, and they\u2019ll play you again.' },
  { name: 'Owner of One Dragon', strength: 3, asks: 'There\u2019s one dragon in my deck. Just the one. If I draw her, you\u2019re in trouble. Shall we duel?', done: 'I play once a day. My dragon needs her rest, and so do I. Come back tomorrow.' },
  { name: 'Person with a Theory', strength: 3, asks: 'I\u2019ve a theory that my deck beats yours. Shall we have a duel and find out?', done: 'I need the night to work that last duel into my theory. Come back tomorrow.' },
  { name: 'Friend of Everyone', strength: 2, asks: 'Oh good, somebody new! Shall we have a duel? We\u2019ll be friends whoever wins.', done: 'You\u2019ve had your duel with me today, and I\u2019ve promised the others a turn. You\u2019re first tomorrow!' },
]
/** The server writes its names with the plain mark. */
export const deckOf = (r: Regular) => r.name.replaceAll('\u2019', '\'')
export const regularOf = (deck: string | undefined) => REGULARS.find(r => deckOf(r) === deck)

/** A game somebody at a table offers the player. */
export interface HallGame { place: string; name: string; look: string; region: number; variant: number; regular: number }

/** Who in the town that is (talk/who.ts): their chair is their number there. */
export const soulAt = (it: Pick<HallGame, 'place'>): string => { const [, town, chair] = it.place.split('/'); return `${town}/hall/${chair}` }

/** Which of them sits in a chair, the first to the fourth, of a town: never two of a sort. */
export const seatIn = (town: number, chair: number) => (town * 3 + chair * 5) % REGULARS.length

/** Gives those at the tables something to be asked: each is gone up to from below their table, and offers a game. */
export function seatThem(room: Area, players: readonly Actor[]) {
  room.sites = room.sites.filter(s => s.id < 70 || s.id > 79)
  players.forEach((a, i) => {
    const site: Site = {
      id: 70 + i, kind: 'thing', name: a.name, region: a.region, x: a.x, y: a.y, ex: a.x, ey: a.y + 1.05, v: 0.5, tall: 1.9, reach: 1.6, prompt: `Ask ${a.name} for a duel`,
      act: (sim, s) => offer(sim, s, a, i + 1),
    }
    room.sites.push(site)
    a.lines = []
    a.serves = site
  })
}

function offer(sim: Sim, site: Site, a: Actor, chair: number) {
  const town = sim.town!.id, regular = seatIn(town, chair), r = REGULARS[regular]
  // Between the asking and the game there is a word, so that nobody finds themselves in one.
  sim.wants.push({ kind: 'ask', ask: 'hallgame', with: { place: `hall/${town}/${chair}/${sim.day}`, name: a.name, look: a.look, region: a.region, variant: a.variant ?? 0, regular } satisfies HallGame })
  say(sim, site, r.asks)
}
