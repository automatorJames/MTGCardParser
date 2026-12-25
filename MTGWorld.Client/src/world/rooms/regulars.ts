import type { Area, Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { say } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'

// Those who sit at the tables of a Duelists' Hall. Each will leave off their game for one with the player, once a day.

/** What sort of player one is, by the name their deck goes by at the game's server (Rivals/HallPlayers.cs), and what they say: as they ask, and once they have had their game for the day. */
export interface Regular { name: string; strength: number; asks: string; done: string }
export const REGULARS: readonly Regular[] = [
  { name: 'Goblin\u2019s Nephew', strength: 2, asks: 'You! You look like somebody with a card I\u2019d like. Uncle says always play for something.', done: 'Tomorrow! I have to tell Uncle how it went. I\u2019ll leave some of it out.' },
  { name: 'Patient Angler', strength: 2, asks: 'Sit down slowly. They can feel you coming. A card each on the table, and the winner keeps both.', done: 'That\u2019s my game for today. It doesn\u2019t do to empty the pond.' },
  { name: 'Sunday Knight', strength: 2, asks: 'I challenge you! Is that how it goes? I only do this at weekends.', done: 'Once a day. It\u2019s in the vows. I wrote the vows.' },
  { name: 'Night-Shift Baker', strength: 2, asks: 'I\u2019ve been up since two, so be gentle. Or don\u2019t. A card of yours against one of mine.', done: 'I\u2019m off to bed. Tomorrow, if the dough allows.' },
  { name: 'Keeper of Large Pets', strength: 2, asks: 'They only want to play! Put a card down and they\u2019ll fetch it.', done: 'They\u2019re all worn out now. Look at them. Tomorrow.' },
  { name: 'Owner of One Dragon', strength: 3, asks: 'I have a dragon in here. One. If I draw her, you\u2019ll hear about it.', done: 'She\u2019s had her exercise. Come back tomorrow.' },
  { name: 'Person with a Theory', strength: 3, asks: 'I\u2019ve worked out why you\u2019ll lose. Would you like to see? It takes a card each.', done: 'I need the night to go over my notes. You were in them.' },
  { name: 'Friend of Everyone', strength: 2, asks: 'Oh good, a new one! Shall we? Whoever wins keeps both cards, and we\u2019ll still be friends.', done: 'I\u2019ve promised everybody a turn. You\u2019re first tomorrow!' },
]
/** The server writes its names with the plain mark. */
export const deckOf = (r: Regular) => r.name.replaceAll('\u2019', '\'')
export const regularOf = (deck: string | undefined) => REGULARS.find(r => deckOf(r) === deck)

/** A game somebody at a table offers the player. */
export interface HallGame { place: string; name: string; look: string; region: number; variant: number; regular: number }

/** Which of them sits in a chair, the first to the fourth, of a town: never two of a sort. */
const sitting = (town: number, chair: number) => (town * 3 + chair * 5) % REGULARS.length

/** Gives those at the tables something to be asked: each is gone up to from below their table, and offers a game. */
export function seatThem(room: Area, players: readonly Actor[]) {
  room.sites = room.sites.filter(s => s.id < 70 || s.id > 79)
  players.forEach((a, i) => {
    const site: Site = {
      id: 70 + i, kind: 'thing', name: a.name, region: a.region, x: a.x, y: a.y, ex: a.x, ey: a.y + 1.05, v: 0.5, tall: 1.9, reach: 1.6, prompt: `Ask ${a.name} for a game`,
      act: (sim, s) => offer(sim, s, a, i + 1),
    }
    room.sites.push(site)
    a.lines = []
    a.serves = site
  })
}

function offer(sim: Sim, site: Site, a: Actor, chair: number) {
  const town = sim.town!.id, regular = sitting(town, chair), r = REGULARS[regular]
  // Between the asking and the game there is a word, so that nobody finds themselves in one.
  sim.wants.push({ kind: 'ask', ask: 'hallgame', with: { place: `hall/${town}/${chair}/${sim.day}`, name: a.name, look: a.look, region: a.region, variant: a.variant ?? 0, regular } satisfies HallGame })
  say(sim, site, r.asks)
}
