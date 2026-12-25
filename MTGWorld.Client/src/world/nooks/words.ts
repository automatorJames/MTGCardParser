import type { Site } from '../area.ts'
import { isNight } from '../day.ts'
import type { Sim } from '../sim.ts'
import { other, soulsIn, tiesOf } from '../talk/who.ts'
import { tideAt } from './hides.ts'
import type { NookKey } from './lay.ts'
import { townBy } from './stories.ts'

// What is said of the nooks: as one comes upon them, by the button, and by the things there.

/** Said once, as one is found. */
export const FINDS: Record<NookKey, string> = {
  statues: 'Four gardeners of stone, and they were all looking the other way a moment ago.',
  letters: 'A palm, a mailbox, and just enough beach to stand on. The flag is up.',
  crabs: 'A boat that came in once and stayed. Something in a teapot has seen you.',
  moonpool: 'Steps go down between the reeds, and there is a light at the bottom.',
  grotto: 'The water comes down like a curtain, and there is a draft behind it.',
  hollow: 'It has a door, a doormat, and a chimney. It is also an oak.',
  tinman: 'Somebody made him to look after a garden. He still does.',
  whale: 'There was a sea here. One of those who lived in it is here yet.',
  picnic: 'A cloth, four plates, and a game that is still going on. Nobody has come back for it.',
  camp: 'The soup is hot. Whoever made it can\u2019t be far, and has gone without their boots.',
}

interface Lines {
  ask: string | ((sim: Sim) => string)
  sound: string
  say(sim: Sim, site: Site): string[]
  /** What the button does where something is hidden. */
  take?: string
}

/** Two people of the nearest town but one, or of two towns, who have something between them. */
const pair = (sim: Sim, at: Site, kinds: readonly string[], n = 0) => {
  const town = townBy(sim.world, at), ties = town ? soulsIn(sim.world, town.id).flatMap(s => tiesOf(sim.world, s.id).map(t => ({ t, me: s, you: other(t, s) }))) : []
  const fit = ties.filter(o => kinds.includes(o.t.kind)), all = fit.length ? fit : ties
  return all.length ? all[n % all.length] : null
}

export const LINES: Record<NookKey, Lines> = {
  statues: {
    ask: 'Read the plinth', sound: 'plinth', take: 'Take what it holds out',
    say: (sim) => ['\u201cPLEASE DON\u2019T STARE AT THE GARDENERS.\u201d', '\u201cThey only work when nobody is looking. They get a great deal done.\u201d', sim.random() < 0.5 ? 'Behind you, something has been very quiet for a while.' : 'The hedge has been cut since you began to read.'],
  },
  letters: {
    ask: 'Open the mailbox', sound: 'paper', take: 'Fish out the bottle',
    say(sim, site) {
      const o = pair(sim, site, ['letter']), l = o && (o.t.kind === 'letter' ? { from: o.t.a, to: o.t.b, about: o.t.about } : { from: o.me, to: o.you, about: o.t.about })
      return l ? [`A letter for ${l.to.name}, in ${l.to.town.name}. It is about ${l.about}, and it has been here ${o.t.years} years.`, `It is from ${l.from.name}, in ${l.from.town.name}: \u201cI\u2019ll take it that no answer means yes.\u201d`, 'On the back, somebody else: \u201cWrong island. Try the large one.\u201d', 'You put it back, and the flag up. The mail goes when it goes.'] : ['A postcard of this island. It is life-size.']
    },
  },
  crabs: {
    ask: 'Ring the ship\u2019s bell', sound: 'shipbell', take: 'Pull up the box',
    say: sim => ['All hands on deck. There are twenty-four of them, and three crabs.', tideAt(sim.hour) < 0.35 ? 'The tide is out. There is a chain in the water, and a box on the end of it.' : 'Under the water something on a chain goes knock, knock. It would be shallower at low tide, about ten.', 'It says GOOD INTENTIONS on the bow. The hole is just below.', 'The one in the teapot salutes. The one in the helmet only salutes the teapot.'],
  },
  moonpool: { ask: 'Go down the stair', sound: 'stairdown', say: () => [] },
  grotto: { ask: 'Walk into the waterfall', sound: 'splosh', say: () => [] },
  hollow: { ask: 'Ring the doorbell', sound: 'doorbell', say: () => [] },
  tinman: {
    ask: 'Say good day to him', sound: 'tinhat', take: 'Lift the pot with nothing in it',
    say: sim => [isNight(sim.hour) ? 'His eyes are shut. He is holding the watering can the way one holds a cat.' : 'He lifts his lid to you, and goes back to the tulip.', `There ${sim.day < 2 ? 'is one flower' : `are ${flowers(sim.day)} flowers`} in a bed for nine. ${flowers(sim.day) < 9 ? 'He looks like somebody with a plan.' : 'He walks along it once more, only to see it.'}`, 'On his back: MOWS, WATERS, WAITS. Somebody has scratched out the first.', 'He gives you the can to hold for a moment. Then he would like it back.'],
  },
  whale: {
    ask: 'Knock on the brow', sound: 'boneknock', take: 'Look it in the eye',
    say: sim => ['It rings, a long way in. The ribs hum with it.', isNight(sim.hour) ? 'All seven ribs, one after another. It would like to hear them, and it is night, and there is nobody about.' : 'All seven ribs, one after another, make a tune. By night it might mean something to somebody.', 'Between two teeth: a very small boat, with nobody in it.'],
  },
  picnic: {
    ask: 'Sit down for a moment', sound: 'sitdown', take: 'Lift the cloth on the basket',
    say(sim, site) {
      const o = pair(sim, site, ['game', 'kin', 'partners'])
      return [...(o ? [`Two of the cups have names on: ${o.me.first} and ${o.you.first}. ${o.you.first} lives in ${o.you.town.name} now, and ${o.me.first} in ${o.me.town.name}.`, `It is ${o.you.first}\u2019s turn, by the look of it. It has been for ${o.t.years} years.`] : ['It is somebody\u2019s turn. It has been for a while.']), 'The tea is cold. The cake is not as old as it should be: somebody brings a new one.', 'An ant goes by with a crumb, and looks at you as if you had come for it.']
    },
  },
  camp: {
    ask: 'Look into the tent', sound: 'tentflap', take: 'Shake out the boot',
    say(sim, site) {
      const town = townBy(sim.world, site), all = town ? soulsIn(sim.world, town.id).filter(s => ['Hunter', 'Fisher', 'Minstrel', 'Healer'].includes(s.trade)) : [], who = all.length ? all[site.id % all.length] : null
      return [isNight(sim.hour) ? 'Nobody. The lamp is lit, the book is open, and the page is warm.' : 'Nobody. There is a book, open on its face: \u201cHow to Be Alone, With Company.\u201d', who ? `In the front of it: \u201c${who.name}, ${town!.name}. If found, I was only out for a walk.\u201d` : 'There is a dent in the pillow, and it is still filling up.', 'The soup wants salt. There is a note by the pot: \u201cI know.\u201d']
    },
  },
}
/** How many are up in the last flower bed: one to begin with, another every other day, and nine is all there is room for. */
export const flowers = (day: number): number => Math.min(9, 1 + Math.floor(day / 2))
