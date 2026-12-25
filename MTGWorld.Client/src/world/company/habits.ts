import { hash2 } from '../rng.ts'

// What the small ones that follow the player are like. Each kind of creature has a habit of its own, and all of that kind have the same.

export type Habit = 'naps' | 'digs' | 'hops' | 'circles' | 'stares' | 'gives'

/** What each does when petted, and now and then of itself; blank stands for its name. */
export const HABITS: Record<Habit, { is: string; petted: string[]; does: string[] }> = {
  naps: { is: 'can sleep anywhere, and does',
    petted: ['wakes up, sees that it is you, and goes back to sleep', 'rolls over in case there is a better side', 'snores, but fondly'],
    does: ['Zzz.', 'kicks one leg', 'mutters about soup'] },
  digs: { is: 'digs holes, and is proud of each',
    petted: ['gets mud on your sleeve, as a present', 'shows you the hole again', 'wags whatever it has got to wag'],
    does: ['has found some dirt under the dirt', 'digs up yesterday\u2019s hole', 'offers you the hole'] },
  hops: { is: 'would sooner be in the air',
    petted: ['hops onto your foot, and off, and on', 'is too happy to hold still for this', 'boing'],
    does: ['Boing.', 'jumps over nothing, and clears it', 'sticks the landing'] },
  circles: { is: 'runs round you, to keep you in',
    petted: ['goes round once more, to be sure of you', 'leans on your leg until you lean back', 'is dizzy, and delighted'],
    does: ['is rounding you up', 'has you surrounded', 'nearly caught its own tail'] },
  stares: { is: 'stares at people until they give in',
    petted: ['stares at you, but warmly', 'blinks slowly, which is a great honor', 'looks just past your ear, at something'],
    does: ['is staring at that tree. The tree started it.', 'does not blink', 'has seen something. It won\u2019t say what.'] },
  gives: { is: 'brings you things you never asked for',
    petted: ['puts a damp leaf in your hand', 'checks your pockets for the last pebble', 'would give you the moon, but it\u2019s heavy'],
    does: ['has brought you a pebble. It\u2019s a good one.', 'has brought you a stick. It had been somebody else\u2019s stick.', 'has brought you a very small bone, and won\u2019t say whose', 'has brought you the pebble again'] },
}
/** What any of them does as somebody comes after the player, when they win, and when they lose. */
export const FRIGHT = ['is behind you, being brave', 'holds on to your bootlace', 'growls, very quietly, so as not to be heard']
export const JOY = ['takes half the credit', 'dances', 'bows, for the two of you', 'growls at where they were']
export const COMFORT = ['sits on your foot, and says nothing', 'thinks the other one cheated', 'has brought you a leaf. It helps.']

const KINDS = Object.keys(HABITS) as Habit[]
const letters = (s: string) => [...s].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 100003, 7)
export const habitOf = (look: string): Habit => KINDS[Math.floor(hash2(letters(look), 5, 61) * KINDS.length)]

const NAMES = ['Biscuit', 'Mister Buttons', 'Crumb', 'Pickle', 'Dumpling', 'Gerald', 'Small Gregory', 'Turnip', 'Waffle', 'Doug', 'Lady Socks', 'Noodle', 'Admiral', 'Peanut', 'Hubert', 'Mango', 'Doorknob', 'Princess', 'Bean', 'Sir Reginald', 'Muffin', 'Kevin', 'Toast', 'Colonel Fluff']
/** What one is called until the player knows better. */
export const calledFirst = (look: string): string => NAMES[Math.floor(hash2(letters(look), 9, 62) * NAMES.length)]
