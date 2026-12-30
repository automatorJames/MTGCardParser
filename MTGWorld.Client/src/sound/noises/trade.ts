import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'

// Money changing hands over a counter. There are several of them, and each deal has any one (paying).

/** A coin that lands on others: two notes that don't quite agree, and a tick. */
function coin(s: Synth, at: number, f = 1900 + Math.random() * 1300, vol = 0.07) {
  s.tone({ type: 'triangle', from: f, long: 0.16, vol, at })
  s.tone({ type: 'sine', from: f * 2.41, long: 0.1, vol: vol * 0.6, at })
  s.hiss({ from: 5200, type: 'highpass', long: 0.02, vol: vol * 0.7, at })
}
/** A bill drawn over another. */
const bill = (s: Synth, at: number, vol = 0.13) => { s.hiss({ from: 2400, to: 4600, q: 0.7, long: 0.075, vol, attack: 0.02, at }); s.hiss({ from: 1100, to: 700, q: 1.4, long: 0.03, vol: vol * 0.6, at: at + 0.06 }) }

export const TRADE: Noises = {
  // A handful of coins poured out.
  coinsPoured: s => { for (let i = 0; i < 9; i++) coin(s, i * 0.042 + Math.random() * 0.025, undefined, 0.075 - i * 0.004) },
  // A full purse set down: a soft thud, and what is in it settles.
  purseDown: s => { s.tone({ type: 'sine', from: 150, to: 62, long: 0.16, vol: 0.42 }); s.hiss({ from: 700, to: 240, type: 'lowpass', long: 0.12, vol: 0.3 }); for (let i = 0; i < 6; i++) coin(s, 0.05 + i * 0.035, 1500 + Math.random() * 700, 0.04) },
  // Bills counted out, and squared on the counter.
  billsCounted: s => { [0, 0.1, 0.19, 0.27, 0.34].forEach(at => bill(s, at)); s.tone({ type: 'sine', from: 240, to: 170, long: 0.05, vol: 0.18, at: 0.5 }); s.hiss({ from: 1600, long: 0.04, vol: 0.12, at: 0.5 }) },
  // One coin spun on the counter until it lies down.
  coinSpun: s => { coin(s, 0, 2300, 0.09); let at = 0.1, gap = 0.085; for (let i = 0; i < 11; i++) { s.tone({ type: 'triangle', from: 2050 + (i % 2) * 260, long: 0.04, vol: 0.06, at }); at += gap; gap *= 0.84 } s.hiss({ from: 3000, long: 0.03, vol: 0.06, at }) },
  // The till: a key, the bell, and the drawer coming out with all that rattles in it.
  tillRung: s => { s.tone({ type: 'triangle', from: 320, to: 210, long: 0.04, vol: 0.2 }); s.bell(2093, 0.6, 0.11, 0.07); s.hiss({ from: 500, to: 1500, long: 0.16, vol: 0.14, attack: 0.03, at: 0.14 }); for (let i = 0; i < 4; i++) coin(s, 0.26 + i * 0.05, undefined, 0.035) },
  // Coins stacked one upon the other, each a little higher.
  coinsStacked: s => { for (let i = 0; i < 5; i++) { coin(s, i * 0.085, 1750 * 1.09 ** i, 0.075); s.tone({ type: 'sine', from: 420, to: 300, long: 0.03, vol: 0.07, at: i * 0.085 }) } },
  // Undone: it is all swept back over the counter.
  sweptBack: s => { s.hiss({ from: 2600, to: 700, q: 0.9, long: 0.26, vol: 0.14, attack: 0.04 }); for (let i = 0; i < 5; i++) coin(s, 0.04 + i * 0.04, 2600 - i * 210, 0.045) },
}

/** Those a deal can sound like. */
export const PAID = ['coinsPoured', 'purseDown', 'billsCounted', 'coinSpun', 'tillRung', 'coinsStacked'] as const
let last = ''
/** Any one of them, but never the same twice running. */
export function paying(luck = Math.random()): string {
  const others = PAID.filter(x => x !== last)
  return (last = others[Math.floor(luck * others.length)])
}
