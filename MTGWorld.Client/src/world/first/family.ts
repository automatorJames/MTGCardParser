import { hourAt } from '../day.ts'
import { HOME_SPOTS } from '../rooms/home.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import type { First } from '../systems/first.ts'

// The player's parents: what they say on the evening a new game begins, and whenever the player comes home.

/** What the father does all day, in the order of the colors. */
const WORK = [
  'Phew. Fourteen hours in the lord\u2019s wheat field today, picking out the stones. Tomorrow we put them back, so that there\u2019s work next week.',
  'Phew. Fourteen hours in the harbor today, scraping barnacles off the bottoms of ships. You have to hold your breath for it.',
  'Phew. Fourteen hours in the bog today, up to my chest, digging peat. I counted nineteen leeches. They\u2019re all still on me.',
  'Phew. Fourteen hours at the smelter today, shoveling slag. My boots melted again. I\u2019ve walked home on what was left.',
  'Phew. Fourteen hours in the forest today, dragging tree stumps up the hill. The ox does that. The ox is off sick.',
]
const COLORS = ['white', 'blue', 'black', 'red', 'green']

/** One thing said by one of them, with what is handed over along with it. */
export interface Word { who: 'father' | 'mother'; says: string; gives?: 'deck' | 'extras' | 'heirloom' }

/** All that is said that evening. heirloom is what the piece the player is given is called, and does, in the very words it is told in elsewhere. */
export function evening(color: number, heirloom: { name: string; does: string } | null): Word[] {
  return [
    { who: 'father', says: WORK[color] },
    { who: 'father', says: 'But listen! There\u2019s a new craze, and it\u2019s sweeping the whole overworld. People duel each other with cards! So I stopped at a vendor on the way home, and spent half of today\u2019s wages on some.' },
    { who: 'father', says: 'I\u2019ve been looking at them all the way home, and I can\u2019t get the hang of it. I turned one sideways, and nothing happened.' },
    { who: 'mother', says: 'It\u2019s not only people. I\u2019ve seen strange creatures marauding about outside. They stop everybody who passes by, and demand a duel with these cards!' },
    { who: 'mother', says: 'You go out there every day, dear. You\u2019d better get good at it, so that you can hold your own.' },
    { who: 'father', says: 'Your mother is right. Git gud, as the young people at work say.' },
    { who: 'father', says: `And I know you\u2019ve always wanted to be a ${COLORS[color]} mage. So I\u2019ve done my best, and built you a deck. It\u2019s a modest one. Here, it\u2019s yours.`, gives: 'deck' },
    { who: 'father', says: 'These were in there too. I didn\u2019t think they were very good for the deck, but you may know better than I do.', gives: 'extras' },
    ...(heirloom ? [{ who: 'mother', says: `And this is from me: the ${heirloom.name}. It\u2019s a family heirloom, so don\u2019t ever sell it! I think it\u2019s meant to\u2026 how did your grandmother put it? \u201c${heirloom.does}\u201d Or something.`, gives: 'heirloom' } satisfies Word] : []),
    { who: 'mother', says: 'We\u2019ve got no coins to give you, I\u2019m afraid. Now off to bed! You can go out and try your cards in the morning.' },
  ]
}

/** What they say later on: first while there is somebody in the brambles near the house, then while hardly any sets are out, and then once the player is known everywhere. */
const MOTHER = {
  first: ['Good luck out there, dear. If a creature wants to duel you, use your father\u2019s deck.', 'I can hear somebody calling for help. It\u2019s coming from just outside, by the brambles.', 'Come home whenever you like. Your bed doesn\u2019t cost anything.'],
  early: ['There you are! Sit down, there\u2019s soup. It\u2019s turnip.', 'You still have the heirloom, haven\u2019t you? You didn\u2019t sell it?', 'You can sleep here whenever you like. It doesn\u2019t cost anything.', 'One of those creatures knocked at the door today. I told it that you were out.'],
  known: ['They talk about you at the well now. I act surprised every time.', 'You look thin. Do guardians never offer you anything to eat?', 'Your old bed is still here. I haven\u2019t let your father sell it.', 'A creature stopped me on the road. I said whose mother I am, and it went away.'],
}
const FATHER = {
  first: ['Good luck out there!'],
  early: ['Have you won with my deck? I knew it. I had a good feeling about those cards.', 'You can put better cards in the deck. I won\u2019t be offended. Not very.', 'I still don\u2019t know what \u201cuntap\u201d means. I nod when they say it.', 'I start again at five tomorrow. Shut the door quietly, will you?'],
  known: ['I tell everybody at work that I built your first deck. They\u2019ve stopped asking.', 'The overseer asked for your autograph. I said it costs a day off.', 'I bought another card with my wages. It\u2019s a land. The vendor said that everybody needs those.'],
}

/** Who is at home: she always is, and he is from the evening until he has to go to work again. */
export function familyOf(sim: Sim): Actor[] {
  const { stage } = sim.system<First>('first'), hour = hourAt(sim.time), when = stage && stage !== 'over' ? 'first' : sim.released < 2 ? 'early' : 'known'
  const one = (who: 'mother' | 'father', lines: readonly string[]): Actor => {
    const at = HOME_SPOTS[who], a = Object.assign(actor(sim, who, sim.color, who === 'mother' ? 'Mother' : 'Father', null, at.x, at.y), { lines: [...lines], facing: Math.PI / 2 })
    // Not the same thing first each time.
    a.said = sim.day % lines.length
    return a
  }
  return [one('mother', MOTHER[when]), ...(stage !== 'home' && (hour >= 18 || hour < 5) ? [one('father', FATHER[when])] : [])]
}
