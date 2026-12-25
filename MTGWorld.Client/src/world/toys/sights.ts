import type { Sim } from '../sim.ts'
import { DAY } from '../day.ts'
import { free } from '../sim/body.ts'

// The eighteen sights of the map, three to a land, in the order of LANDS: what each is called, and what there is to do at it.
// How each looks is in art/sights, by the same number, and what of it moves in render/shows/sights.

/** One leap of a flight that is none of the player's doing: to where, how high it goes above the higher end, how long it takes, and how high up it ends. */
export interface Hop { x: number; y: number; high: number; long: number; end?: number }

/** What a sight has to work with: how often it was tried, and what it can do to the player. */
export interface Doing {
  sim: Sim
  x: number
  y: number
  /** Which try this is, from 0. */
  n: number
  /** Says it above the thing, the next of some lines by the try it is unless told which. */
  say(...lines: string[]): void
  noise(kind: string, force?: number): void
  fly(...hops: Hop[]): void
  /** A free spot so far off, about that way. */
  land(way: number, far: number): { x: number; y: number }
  /** Does something later on, in so many seconds. */
  later(seconds: number, what: () => void): void
  /** Jumps carry further up for so many seconds. */
  light(seconds: number): void
}

export interface Sight { name: string; prompt: string; tall: number; act(d: Doing): void }

export const SIGHTS: readonly Sight[] = [
  // The White lands.
  { name: 'The Problem', prompt: 'Make a move', tall: 3.4, act: d => {
    d.noise('chess')
    d.say('White to play and mate in two. It has been White\u2019s move since Alpha.', 'You push a pawn. Somewhere, a grandmaster winces.', 'Nine white pawns. You count again. Nine.', 'You think for a long time. The pawn thinks for longer.', 'Black offers a draw. White looks at its hand, and draws.')
  } },
  { name: 'An Angel\u2019s Feather', prompt: 'Take a wisp of it', tall: 5.4, act: d => {
    d.noise('feather')
    d.light(45)
    d.say('You feel lighter. Try jumping.', 'It tickles all the way down to your boots. Try jumping.', 'Whoever lost this has not come back for it. They may be larger than you had thought.')
  } },
  { name: 'The Hasty Sundial', prompt: 'Lean on the hand', tall: 3.6, act: d => {
    d.noise('dial')
    d.sim.time += DAY / 8
    d.say('Three hours go by. The sun looks embarrassed.', 'It is suddenly later. You have missed something, probably lunch.', 'The day goes round a notch. Somewhere, bread burns.')
  } },
  // The Blue lands.
  { name: 'The Ship in the Bottle', prompt: 'Tap on the glass', tall: 4.2, act: d => {
    d.noise('glass')
    d.say('A very small voice shouts, \u201cLand!\u201d', 'A very small voice shouts, \u201cIt\u2019s the finger again!\u201d', 'Someone in there is writing a message. They look about for something to put it in.', 'The crew has mutinied, and mutinied back. There isn\u2019t much else to do.')
  } },
  { name: 'The Lighthouse on the Turtle', prompt: 'Knock on the shell', tall: 7, act: d => {
    d.noise('shell')
    d.say('It has been on its way for two hundred years. It is nearly there.', 'One eye opens. It looks at you, at the sea, and at you again. The eye closes. That took a minute.', 'The keeper leans out. \u201cDon\u2019t wake her! We\u2019d have to change all the maps!\u201d')
  } },
  { name: 'The Wave', prompt: 'Touch it', tall: 5.6, act: d => {
    d.noise('drip')
    d.say('Quite solid. It was about to break when somebody said \u201cwait.\u201d', 'A single drop falls. You both hold your breath.', 'It is due any century now.', 'There is a surfer in there, right at the top. He is still having the time of his life.')
  } },
  // The Black lands.
  { name: 'The Civil Skull', prompt: 'Say good evening', tall: 4.4, act: d => {
    d.noise('skull')
    d.say('\u201cGood evening! Forgive me if I don\u2019t get up.\u201d', '\u201cYou\u2019re very kind to stop. Most people scream.\u201d', '\u201cMay I say, you have a lovely skull. No, no: don\u2019t get it out on my account.\u201d', '\u201cI used to be a giant. One tries to stay humble.\u201d', '\u201cIf you see the rest of me, would you say I was asking?\u201d', '\u201cMind how you go. I didn\u2019t.\u201d')
  } },
  { name: 'The Stubborn Candle', prompt: 'Blow it out', tall: 5.4, act: d => {
    d.noise('puff')
    d.later(1.5, () => d.noise('relit'))
    d.say('Out! ...No.', 'You take a very deep breath. It leans, and waits for you to finish.', 'It went out, and came back in.', 'You have now blown harder than anyone since a dragon in the year of the drought. It flickers politely.', 'You could swear it stuck out its tongue.')
  } },
  { name: 'The Bone Organ', prompt: 'Play a little', tall: 5, act: d => {
    d.noise('organ', 1 + (d.n % 5))
    d.say('A chord goes out over the marsh. Something out there hums along.', 'You find the pedal. It is a foot.', 'The next part goes up. You can feel it in your ribs, and in several other ribs.', 'You take the sad bit slowly. A ghost blows its nose.', 'And the ending! Applause, from under the ground.')
  } },
  // The Red lands.
  { name: 'Goblin Rocket Number One', prompt: 'Light the fuse', tall: 5.6, act: d => {
    d.noise('fuse')
    d.say('\u201cThree!\u201d yells a goblin who wasn\u2019t there before. \u201cSeven! Two! ...What comes after two?\u201d', '\u201cNumber One goes up today!\u201d It has been Number One for a while. None of the others came back to be counted.', '\u201cStand well back!\u201d The goblin is not standing well back.')
    d.later(2.2, () => {
      d.noise('rocket')
      d.sim.soot = 9
      d.fly({ ...d.land(Math.atan2(d.sim.player.y - d.y, d.sim.player.x - d.x), 6), high: 2.2, long: 1 })
    })
  } },
  { name: 'The Dragon\u2019s Egg', prompt: 'Knock on it', tall: 4.2, act: d => {
    const k = 1 + (d.n % 5)
    d.noise('knock', k)
    d.later(0.5 + k * 0.24, () => { d.noise('knockback', k + 1); if (k === 5) d.say('Six. It can count further than you had meant to go.') })
    d.say('You knock. ...It knocks back. Twice.', 'You knock twice. Three knocks. It\u2019s warm.', 'Three. ...Four. Somebody is enjoying this.', 'Four! ...Five! A crack, or a smile.', 'You knock five times.')
  } },
  { name: 'The Rock That Is About to Fall', prompt: 'Push it with one finger', tall: 5.2, act: d => {
    d.noise('creak')
    d.say('It tips. It tips further. It thinks better of it.', 'It has been about to fall for ten thousand years. You have not hurried it.', 'You step back very, very slowly.', 'A lizard on top of it gives you a look.')
  } },
  // The Green lands.
  { name: 'The Swing', prompt: 'Have a go on the swing', tall: 6.6, act: d => {
    d.noise('swing')
    const a = { x: d.x, y: d.y + 2.1 }
    d.fly({ x: a.x, y: d.y + 1.3, high: 0.5, long: 0.55, end: 1.3 }, { x: a.x, y: d.y + 3.4, high: 0.2, long: 0.75, end: 1.9 }, { x: a.x, y: d.y + 0.6, high: 0.2, long: 0.85, end: 2.2 }, { ...d.land(Math.PI / 2, 11), high: 2.6, long: 1.5 })
    d.later(3.7, () => d.say('Higher!', 'The tree seems to have done that on purpose.', 'You let go at the top, as one does.'))
  } },
  { name: 'The Springy Toadstool', prompt: 'Climb on and bounce', tall: 4, act: d => {
    const top = 2.3, on = (high: number, long: number): Hop => ({ x: d.x, y: d.y, high, long, end: top })
    d.noise('boing', 1)
    ;[0.75, 1.75, 2.95, 4.35].forEach((t, i) => d.later(t, () => d.noise('boing', i + 2)))
    d.fly(on(1, 0.75), on(1.3, 1), on(2, 1.2), on(3, 1.4), { ...d.land(Math.PI / 2, 5), high: 3, long: 1.3 })
    d.later(5.7, () => d.say('Again?', 'A small sign: MUST BE THIS TALL. The arrow points at the moon.', 'You feel an inch shorter.'))
  } },
  { name: 'The Sleeper\u2019s Nose', prompt: 'Tickle it', tall: 3.8, act: d => {
    const n = d.n % 3
    d.noise(n === 2 ? 'ahchoo' : 'snuffle', n + 1)
    d.say('The hill twitches.', 'A long breath in. A longer one. ...No, it\u2019s gone.', 'AAH...')
    if (n === 2) d.later(0.9, () => { d.noise('sneeze'); d.fly({ ...d.land(Math.atan2(d.sim.player.y - d.y, d.sim.player.x - d.x), 12), high: 4, long: 1.6 }) })
    if (n === 2) d.later(3.2, () => d.say('\u201cBless me,\u201d says the hill, and sleeps on.', '\u201cBless me,\u201d says the hill, and sleeps on.', '\u201cBless me,\u201d says the hill, and sleeps on.'))
  } },
  // The Colorless lands.
  { name: 'The Big Red Button', prompt: 'Don\u2019t press it', tall: 3.2, act: d => {
    d.noise('button')
    d.say('Nothing happens.', 'Nothing happens again.', 'Far away, a duck is informed.', 'A light comes on in a room you will never see.', 'Every coin you have turns over in your purse. Now they\u2019re the other way up.', 'You have been added to a list. It\u2019s a nice list.', 'The sign says DAYS SINCE LAST PRESSED. It said 0 before, too.')
    if (d.n % 7 === 3) d.later(0.4, () => d.noise('fanfare'))
  } },
  { name: 'The Monolith', prompt: 'Plug it in', tall: 6.2, act: d => {
    d.noise('hum')
    d.later(5, () => { d.noise('unplug'); d.say('The plug falls out.', 'The plug falls out. It has been doing that.', 'The plug falls out. You nearly had it.') })
    d.say('It hums. Every light comes on. \u201cTHANK YOU FOR HOLDING.\u201d', '\u201cYOUR CALL IS IMPORTANT TO US. YOU ARE NUMBER... THREE.\u201d', '\u201cGREETINGS. BEFORE WE REVEAL ALL, A SHORT SURVEY.\u201d')
  } },
  { name: 'The Clockwork Heavens', prompt: 'Wind it up', tall: 5, act: d => {
    d.noise('wind')
    d.say('Round they go. The smallest is labeled YOU ARE HERE. The others are labeled THERE.', 'Two of the worlds pass, and nod.', 'It tells the time on nine planes at once. On one of them it is always lunch.')
  } },
]

/** A spot one can stand on, about so far off that way; or failing any, where the player is. */
export function landing(sim: Sim, x: number, y: number, way: number, far: number): { x: number; y: number } {
  const p = sim.player, a = sim.area
  for (let less = 0; less < far - 2; less++) for (const off of [0, 0.3, -0.3, 0.6, -0.6, 0.9, -0.9]) {
    const u = Math.floor(x + Math.cos(way + off) * (far - less)) + 0.5, v = Math.floor(y + Math.sin(way + off) * (far - less)) + 0.5, k = Math.floor(v) * a.w + Math.floor(u)
    if (u < 2 || v < 2 || u > a.w - 2 || v > a.h - 2 || a.blocked[k] || a.hurdle[k] || !a.level[k] || !sim.reached[k] || !free(sim, p, u, v)) continue
    return { x: u, y: v }
  }
  return { x: p.x, y: p.y }
}
