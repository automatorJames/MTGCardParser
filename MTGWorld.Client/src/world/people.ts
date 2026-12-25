import { KEEPS } from './names.ts'
import { pick, type Rng } from './rng.ts'

// Who lives in the towns, as data: what they do, how that dresses them, and what they have to say.

export type Hat = 'cap' | 'brim' | 'scarf' | 'feather' | 'hood' | 'helm'

export interface Trade {
  name: string
  /** What one of the trade may wear on the head; null is nothing. */
  hats: (Hat | null)[]
  apron?: string
  robe?: boolean
  cape?: boolean
  pack?: boolean
  hold?: 'cane' | 'basket' | 'staff'
  build?: 'child' | 'wide' | 'old'
  lines: string[]
}

export const TRADES: Trade[] = [
  { name: 'Baker', hats: ['cap', 'scarf', null], apron: '#f3ead0', hold: 'basket', lines: [
    'Fresh loaves! Well, fresh this morning. Well, yesterday morning.', 'I trade bread for gossip. You look like you have gossip.', 'A knight once paid me with a card. My daughter won\u2019t give it back.'] },
  { name: 'Smith', hats: [null, null, 'cap'], apron: '#5a4030', build: 'wide', lines: [
    'If it bends, I straighten it. If it\u2019s straight, somebody asks me to bend it.', 'Swing that thing at a brute and you\u2019ll only annoy it. Swing, then run.', 'That blade of yours has seen some road.'] },
  { name: 'Farmer', hats: ['brim', 'brim', null], lines: [
    'The scarecrow moved again. I didn\u2019t move it.', 'Good soil here. Stubborn, but good.', 'Rain would be nice. Not too much, mind.'] },
  { name: 'Fisher', hats: ['brim', 'cap', null], hold: 'basket', lines: [
    'You should have seen the one that got away. It had legs.', 'Bridges lose their planks out there. Look before you step.', 'Quiet water, loud thoughts. That\u2019s fishing.'] },
  { name: 'Innkeeper', hats: [null, 'cap'], apron: '#c9b98a', build: 'wide', lines: [
    'Beds are clean, stew is hot, and I ask no questions. Where are you from?', 'Two duelists broke a table last night. Over a rules question!', 'We\u2019re closed just now. Come back when we\u2019re open.'] },
  { name: 'Weaver', hats: ['scarf', null], robe: true, lines: [
    'Every cloak tells you where its owner has been. Yours says mud.', 'I dye everything myself. My hands were blue for a month.', 'Loose thread there. No, don\u2019t pull it.'] },
  { name: 'Healer', hats: ['hood'], robe: true, hold: 'staff', lines: [
    'Sit still, breathe slowly, and stop fighting wolves. That\u2019s my advice.', 'Moss for cuts, mint for headaches, soup for everything else.', 'You\u2019re in one piece. Try to keep it that way.'] },
  { name: 'Elder', hats: [null, null, 'hood'], robe: true, hold: 'cane', build: 'old', lines: [
    'I have seen five castles rise in this world. Only the roads ever got shorter.', 'In my day we walked uphill, and had to jump at every step.', 'You remind me of someone. She never listened either.'] },
  { name: 'Child', hats: [null, null, 'cap'], build: 'child', lines: [
    'I\u2019m going to be a duelist too! Or a wolf.', 'Bet you can\u2019t jump over the well.', 'Did you see a golden courier? I almost caught one once!'] },
  { name: 'Hunter', hats: ['hood', 'feather'], cape: true, lines: [
    'When a bush rustles and there\u2019s no wind, get ready to strike.', 'Couriers are quick, but they\u2019re nervous. Wait for the stumble.', 'High ground slows you down more than it slows the wolves.'] },
  { name: 'Card Trader', hats: ['feather', 'brim'], cape: true, lines: [
    'Rare cards! Common prices! Neither of those is true today.', 'I buy, I sell, I pretend not to be impressed.', 'The best cards are never in my case. They\u2019re out there, running away.'] },
  { name: 'Watch', hats: ['helm'], hold: 'staff', lines: [
    'No blades drawn in town. House rule.', 'All quiet. I like all quiet.', 'The Wardens out there don\u2019t chase. But they don\u2019t move, either.'] },
  { name: 'Minstrel', hats: ['feather'], lines: [
    'I\u2019m writing a song about you. What rhymes with \u201clost\u201d?', 'Everyone wants the sad one. Then everyone cries. Every time.', 'I know forty songs, and thirty of them are this one.'] },
  { name: 'Traveler', hats: ['brim', 'hood', null], pack: true, cape: true, lines: [
    'Keep to the road and your feet will thank you. You\u2019ll go faster, too.', 'I\u2019ve been walking for a month. I think I went in a circle.', 'The further from home, the meaner the locals.'] },
]

const NAMES = [
  ['Alda', 'Bram', 'Celia', 'Dorin', 'Elsbeth', 'Garrick', 'Hale', 'Isolde', 'Joss', 'Linnet', 'Marten', 'Orla', 'Perrin', 'Rosalind', 'Tobias', 'Wenna'],
  ['Amaris', 'Brine', 'Corin', 'Delphi', 'Finnian', 'Isla', 'Kai', 'Lirren', 'Marlow', 'Nerys', 'Ondine', 'Pell', 'Rill', 'Sabine', 'Teague', 'Wade'],
  ['Ansgar', 'Bramble', 'Corvina', 'Drusk', 'Edda', 'Grisel', 'Hesper', 'Ivo', 'Lorn', 'Morwen', 'Nettle', 'Osric', 'Ravenna', 'Sable', 'Thessaly', 'Yorick'],
  ['Asha', 'Brannoc', 'Cinder', 'Dagna', 'Emberly', 'Farrow', 'Garnet', 'Hask', 'Jarl', 'Kessa', 'Magda', 'Orrin', 'Ruska', 'Sorrel', 'Torvald', 'Vesna'],
  ['Aspen', 'Briony', 'Cedric', 'Dell', 'Eamon', 'Fennel', 'Gwill', 'Hazel', 'Ivy', 'Linden', 'Maren', 'Nolan', 'Oakley', 'Rowan', 'Sylvie', 'Tamsin'],
  ['Arden', 'Bryn', 'Carrow', 'Dilys', 'Effie', 'Gorsey', 'Hob', 'Innes', 'Lachlan', 'Merrin', 'Nessa', 'Peigi', 'Ronan', 'Skye', 'Tansy', 'Wren'],
  ['Abel', 'Blanche', 'Calder', 'Dune', 'Esker', 'Flora', 'Gale', 'Halite', 'Juniper', 'Lorne', 'Mica', 'Nadir', 'Opal', 'Quill', 'Sandor', 'Zeph'],
  ['Axel', 'Bolton', 'Clement', 'Dottie', 'Etta', 'Ferris', 'Gimble', 'Hinge', 'Ida', 'Knurl', 'Lathe', 'Mabel', 'Otto', 'Piston', 'Rivet', 'Winnie'],
  ['Ada', 'Beryl', 'Cobb', 'Dara', 'Emmet', 'Flange', 'Gauge', 'Hollis', 'Iris', 'Jory', 'Kelvin', 'Lumen', 'Nickel', 'Pascal', 'Sterling', 'Tess'],
]

/** What anyone in a land might say. */
const OF_THE_LAND = [
  ['The wheat\u2019s tall this year. You could hide a wolf in it. Somebody has.', 'You can see {keep} from the hill, when the light is right.', 'Welcome to {town}. Wipe your boots.'],
  ['Tide\u2019s coming in. It usually is.', 'They say {keep} hums at night. I say that\u2019s the wind.', 'Everything in {town} is a little bit damp. You get used to it.'],
  ['Don\u2019t mind the glow. It\u2019s only the mushrooms. Mostly.', 'Nobody goes to {keep}. Well, nobody comes back from it.', '{town} is lovely in the dark. That\u2019s lucky.'],
  ['Mind the cracks. Some of them go all the way down.', 'You can feel {keep} through your boots when it rumbles.', '{town} was built on a slope. Then on another slope.'],
  ['The trees were here first. We try to be polite about it.', '{keep} wasn\u2019t built, you know. It grew.', 'You\u2019ll find {town} hard to leave. The paths move.'],
  ['Nobody owns the heath. The wind thinks it does.', 'The scarecrows walk at night. By day too, if I\u2019m honest.', '{town} belongs to nobody. That\u2019s why we like it.'],
  ['It\u2019s very flat. That\u2019s all there is to say about it.', 'Those bones? Something big. Something slow. Not any more.', 'You can see visitors coming to {town} a whole day off.'],
  ['We don\u2019t know what the machine was for. We hang our washing on it.', 'Sometimes one of the big wheels turns. Only a little.', 'In {town} everything squeaks. You\u2019ll stop hearing it.'],
  ['The ground hums at noon. You could set a clock by it. We did.', '{keep} has never been switched on. Nobody will say who checked.', 'Nothing in {town} is any color in particular. It goes with everything.'],
]
const ANYONE = ['Heading out? {next} isn\u2019t far, if nothing eats you.', 'Someone from {next} told me the same story. Hers had more dragons.', 'Lovely day for it. Whatever it is.', 'Oh! You startled me.', 'If something leaps out at you, don\u2019t run. Hit it.', 'Have we met? No? Well, now we have.']

export interface Person {
  name: string
  /** Settles how they look: the trade in thousands, and a number of their own. */
  variant: number
  size: number
  lines: string[]
}

export const tradeOf = (variant: number): Trade => TRADES[Math.floor(variant / 1000)]

/** The people of one town: no two of a name, and trades only repeated once every trade is there. */
export function townsfolk(r: Rng, region: number, town: string, next: string, count: number): Person[] {
  const names = [...NAMES[region]], people: Person[] = []
  let trades: number[] = []
  const keep = KEEPS[region] ?? ''
  const say = (s: string) => s.replace('{town}', town).replace('{next}', next).replace(/^\{keep\}/, keep).replace('{keep}', keep.replace('The ', 'the '))
  while (people.length < count && names.length) {
    if (!trades.length) trades = TRADES.map((_, i) => i)
    const t = trades.splice(Math.floor(r() * trades.length), 1)[0], trade = TRADES[t]
    const name = names.splice(Math.floor(r() * names.length), 1)[0]
    const child = trade.build === 'child'
    people.push({
      name: child ? name : `${name} the ${trade.name === 'Watch' ? 'Watchful' : trade.name}`,
      variant: t * 1000 + Math.floor(r() * 1000),
      size: child ? 0.74 + r() * 0.08 : trade.build === 'old' ? 0.88 + r() * 0.06 : 0.92 + r() * 0.16,
      lines: [pick(r, trade.lines), say(pick(r, OF_THE_LAND[region])), pick(r, trade.lines), say(pick(r, ANYONE))].filter((l, i, all) => all.indexOf(l) === i),
    })
  }
  return people
}

/** What there is to see at the things that stand in a town. */
export const THINGS = {
  well: { name: 'Well', lines: ['Cold, clear water, a long way down.', 'A few coins glint at the bottom. Somebody\u2019s wishes.', 'You call down. Something calls back. Probably an echo.'] },
  board: { name: 'Notice Board', lines: ['\u201cWANTED: one golden courier. Alive, and preferably out of breath.\u201d', '\u201cLOST: goat. Answers to Duke. Bites.\u201d', '\u201cDUELS every evening. No spectators in the front row.\u201d'] },
  stall: { name: 'Market Stall', lines: ['Fruit, buttons, and a jar of something green.'] },
} as const

/** What lies on the two stalls of a town, by its land. */
export const WARES: readonly (readonly [string[], string[]])[] = [
  [['Loaves, in the order of their size.', 'The apples look good. The price does not.', '\u201cHONEY. FROM BEES WE KNOW.\u201d'], ['Ribbons, medals, and medals for tying ribbons.', 'A tray of small shields. For pets, it says.', 'A sign says \u201cBack soon.\u201d It has been dusted.']],
  [['Something with eight arms is holding up its own price tag.', 'Oysters. One of them is a clock.', '\u201cFRESH TODAY.\u201d Today has been crossed out and written in again.'], ['Rope, by the yard, the fathom, and the anecdote.', 'Maps of places that have since moved.', 'A jar of sea. \u201cREFILL: FREE.\u201d']],
  [['Mushrooms. The chatty ones cost more.', 'Seven sorts of black thread, and a needle that points north.', 'A jar of something green looks at you, and then away.'], ['Secondhand hats. Firsthand worms.', 'Candles that burn from the other end.', '\u201cBACK SOON.\u201d The cobwebs have cobwebs on them.']],
  [['Peppers. The seller is wearing gloves, and goggles.', 'Coal, sorted by temper.', '\u201cTHEY\u2019RE NOT BURNT. THEY\u2019RE DONE.\u201d'], ['Fireworks, unlabeled, next to a candle.', 'Horseshoes, bent into other shapes by somebody bored.', 'A goblin offers you a brick. It\u2019s a good brick.']],
  [['Acorns, change given in acorns.', 'Honey, with the bear\u2019s own signature.', 'Turnips. They were asked first.'], ['Socks, knitted for legs you haven\u2019t got.', 'Seeds. \u201cSURPRISE\u201d is a kind of seed, apparently.', 'A wasp is minding the jam.']],
  [['Heather honey, heather tea, heather soap. Don\u2019t mix them up.', 'A whole cheese with a bite out of it, and somebody whistling.', 'Wool. It\u2019s still attached to the seller.'], ['Weather, in bottles. The windy ones rattle.', 'Scarecrow parts. The hats are extra.', 'Lost gloves, paired up by a hopeful person.']],
  [['Salt: fine, coarse, and conversational.', 'Water. \u201cWORTH IT.\u201d', 'One melon. People come to look at it.'], ['Shade, by the hour. It\u2019s an umbrella.', 'Teeth of something. \u201cBELIEVED FINISHED WITH THEM.\u201d', 'A pile of flat stones. \u201cFLATTER INSIDE.\u201d']],
  [['Screws, sorted by somebody who gave up at \u201cmisc.\u201d', 'A clock that\u2019s right, and won\u2019t let it drop.', 'Springs. You reach for one. Now they\u2019re all awake.'], ['Oil: for hinges, for engines, for salads. Read the label.', 'Left-hand gloves, for people with the machine.', 'A tin that ticks. \u201cNOT RETURNABLE.\u201d']],
  [['\u201cITEMS.\u201d That\u2019s all the sign says.', 'Batteries, in a flavor called \u201cplain.\u201d', 'A cube. A larger cube. The smaller cube costs more.'], ['Spare thumbs, for those who came without.', 'It scans you. It offers you a hat. It\u2019s the right hat.', 'A stack of forms, sold as reading.']],
]
