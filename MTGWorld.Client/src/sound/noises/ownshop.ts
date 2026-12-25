import type { Noises } from './index.ts'

/** The bell over the shop door, twice, and the drawer of the till. */
export const ownshop: Noises = {
  shopbell: s => { for (const [f, at] of [[1568, 0], [2093, 0.09], [1568, 0.21]]) { s.tone({ type: 'sine', from: f, long: 0.5, vol: 0.09, at }); s.tone({ type: 'triangle', from: f * 2.76, long: 0.12, vol: 0.025, at }) } },
  till: s => { s.hiss({ from: 900, to: 2400, type: 'bandpass', long: 0.1, vol: 0.14 }); s.tone({ type: 'sine', from: 2637, long: 0.7, vol: 0.12, at: 0.1 }); for (let i = 0; i < 4; i++) s.tone({ type: 'triangle', from: 1900 - i * 130, long: 0.05, vol: 0.07, at: 0.2 + i * 0.06 }) },
}
