import type { Happening } from '../../world/sim.ts'
import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'
import { pitch } from './wild.ts'

// What the things to break sound like, each of its own stuff, and those who pass by. All of it is quiet, and whatever has a note has one of the land's.

const crack = (s: Synth, from: number, at = 0, vol = 0.14) => { s.hiss({ from, to: from * 0.45, long: 0.07, vol, at }); s.tone({ type: 'triangle', from: from * 0.22, to: from * 0.12, long: 0.09, vol: vol * 1.2, at }) }
/** Bits that land, one after another, each lower and later. */
const bits = (s: Synth, f: number, n: number, vol: number) => { for (let i = 0; i < n; i++) s.tone({ type: 'triangle', from: f * (1 - i * 0.08), to: f * (0.86 - i * 0.08), long: 0.05, vol: vol * (1 - i / (n + 1)), at: 0.16 + i * (0.07 + i * 0.018) }) }
const note = (h: Happening, i: number) => pitch(h.region, ((Math.round(i) % 5) + 5) % 5)

export const MARVELS: Noises = {
  crateburst: s => { crack(s, 1500); crack(s, 1050, 0.045, 0.11); crack(s, 760, 0.1, 0.08); bits(s, 230, 4, 0.1) },
  barrelburst: s => { crack(s, 900, 0, 0.17); s.tone({ from: 118, to: 70, long: 0.24, vol: 0.24 }); for (let i = 0; i < 3; i++) s.bell(620 - i * 70, 0.22, 0.035, 0.12 + i * 0.11); bits(s, 200, 4, 0.09) },
  pumpkinburst: s => { s.hiss({ from: 520, to: 170, type: 'lowpass', long: 0.16, vol: 0.3 }); s.tone({ from: 210, to: 76, long: 0.15, vol: 0.26 }); s.tone({ from: 430, to: 250, long: 0.05, vol: 0.1, at: 0.09 }); s.tone({ from: 380, to: 210, long: 0.05, vol: 0.07, at: 0.17 }) },
  potburst: (s, h) => { s.hiss({ from: 2300, to: 1100, long: 0.08, vol: 0.12 }); [4, 2, 3, 0].forEach((i, n) => s.tone({ type: 'triangle', from: note(h, i) * 2, to: note(h, i) * 1.94, long: 0.09, vol: 0.09 - n * 0.015, at: n * 0.045 })) },
  puffballburst: (s, h) => { s.hiss({ from: 700, to: 260, type: 'lowpass', long: 0.32, vol: 0.2, attack: 0.012 }); s.tone({ from: note(h, h.force) * 0.98, to: note(h, h.force), long: 0.22, vol: 0.11, attack: 0.01 }) },
  chime: (s, h) => { const f = note(h, h.force) * 2; s.bell(f, 1.3, 0.09); s.tone({ from: f, long: 1.1, vol: 0.035, attack: 0.06, waver: [4.6, 0.005] }) },
  chimeburst: (s, h) => { s.hiss({ from: 3600, to: 1900, long: 0.1, vol: 0.05 }); [0, 2, 4, 3].forEach((i, n) => s.bell(note(h, i) * 2, 1, 0.055, n * 0.055)) },
  snowmanburst: s => { s.hiss({ from: 900, to: 300, type: 'lowpass', long: 0.26, vol: 0.26 }); s.tone({ from: 150, to: 74, long: 0.2, vol: 0.2, at: 0.03 }); s.hiss({ from: 1300, to: 700, long: 0.1, vol: 0.05, at: 0.2 }) },
  coldhands: s => { s.hiss({ from: 1100, to: 500, long: 0.08, vol: 0.12 }); s.tone({ from: 300, to: 760, long: 0.2, vol: 0.12, at: 0.02 }) },
  eggburst: (s, h) => { s.tone({ from: 1100, to: 260, long: 0.34, vol: 0.09, waver: [17, 0.09] }); [4, 3, 1, 0].forEach((i, n) => s.bell(note(h, i) * 2, 0.3, 0.05, 0.08 + n * 0.08)) },
  hatches: (s, h) => { [0, 2, 4].forEach((i, n) => s.tone({ pulse: 0.25, from: note(h, i) * 2, long: 0.06, vol: 0.05, at: n * 0.06 })); s.hiss({ from: 2400, long: 0.03, vol: 0.06 }) },
  tock: (s, h) => { s.tone({ type: 'triangle', from: h.force > 1.2 ? 900 : 760, to: 640, long: 0.025, vol: 0.09 }) },
  hiveburst: s => { s.hiss({ from: 620, to: 240, type: 'lowpass', long: 0.16, vol: 0.22 }); s.tone({ from: 190, to: 96, long: 0.13, vol: 0.2 }) },
  bees: s => { for (let i = 0; i < 3; i++) s.tone({ pulse: 0.35, from: 206 + i * 11, to: 232 + i * 9, long: 1.5, vol: 0.022, attack: 0.2, at: 0.1 + i * 0.07, waver: [9 + i * 2, 0.03] }) },
  sting: s => s.tone({ from: 700, to: 300, long: 0.1, vol: 0.12 }),
  rolls: s => { s.tone({ from: 150, to: 100, long: 0.14, vol: 0.24 }); s.hiss({ from: 500, long: 0.05, vol: 0.12 }) },
  trundle: (s, h) => s.tone({ type: 'triangle', from: 74 + h.force * 3, to: 62, long: 0.12, vol: 0.05 + h.force * 0.012, attack: 0.015 }),
  bump: s => s.tone({ from: 130, to: 76, long: 0.12, vol: 0.2 }),
  glug: s => { s.hiss({ from: 1100, to: 400, long: 0.2, vol: 0.12 }); [240, 300, 370].forEach((f, i) => s.tone({ from: f, to: f * 1.7, long: 0.08, vol: 0.12, at: 0.1 + i * 0.11 })) },
  occupied: s => { s.tone({ from: 170, to: 120, long: 0.08, vol: 0.18 }); [330, 294, 392].forEach((f, i) => s.tone({ pulse: 0.3, from: f, to: f * 0.96, long: 0.07, vol: 0.05, at: 0.08 + i * 0.085 })) },
  evicted: s => [392, 440, 370, 494].forEach((f, i) => s.tone({ pulse: 0.3, from: f, to: f * 1.1, long: 0.06, vol: 0.05, at: 0.05 + i * 0.07 })),
  atchoo: s => { s.tone({ from: 420, to: 620, long: 0.1, vol: 0.07 }); s.hiss({ from: 2200, to: 900, long: 0.13, vol: 0.1, at: 0.12 }) },
  mow: s => { s.hiss({ from: 1900 + Math.random() * 700, to: 900, long: 0.08, vol: 0.05 }) },
  'coins-out': (s, h) => { for (let i = 0; i < Math.min(4, h.force); i++) s.tone({ type: 'triangle', from: 1320 + i * 180, to: 1300 + i * 180, long: 0.09, vol: 0.06, at: 0.05 + i * 0.07 }) },
  'button-out': s => { s.tone({ type: 'triangle', from: 640, long: 0.05, vol: 0.1 }); s.tone({ type: 'triangle', from: 520, long: 0.05, vol: 0.07, at: 0.12 }) },
  'card-out': (s, h) => [0, 1, 2, 4].forEach((i, n) => s.bell(note(h, i) * 2, 0.6, 0.06, n * 0.09)),
  // The small ones.
  croak: (s, h) => { const f = 150 + h.force * 60; for (let i = 0; i < 2; i++) s.tone({ pulse: 0.3, from: f, to: f * 1.5, long: 0.055, vol: 0.05, at: i * 0.09 }) },
  plip: s => s.tone({ from: 480, to: 900, long: 0.06, vol: 0.09 }),
  caw: (s, h) => { const f = 330 + h.force * 90; s.tone({ pulse: 0.2, from: f, to: f * 0.72, long: 0.13, vol: 0.028 }); s.hiss({ from: 900, to: 500, long: 0.16, vol: 0.04 }) },
  'drawn-in': s => s.tone({ from: 520, to: 260, long: 0.07, vol: 0.06 }),
  // Those who pass by.
  trill: (s, h) => { const i = Math.round(h.force); [0, 2, 1].forEach((k, n) => { const f = note(h, i + k) * 2; s.tone({ from: f, to: f * 1.015, long: 0.17, vol: 0.075, attack: 0.012, at: n * 0.12, waver: [14, 0.012] }) }) },
  // Five notes, one to a feather.
  'five-notes': (s, h) => [0, 2, 1, 3, 4].forEach((i, n) => { const f = note(h, i) * 2, at = 0.35 + n * 0.42; s.tone({ from: f * 0.985, to: f, long: 0.5, vol: 0.09, attack: 0.02, at, waver: [6, 0.007] }); s.tone({ type: 'triangle', from: f / 2, long: 0.6, vol: 0.035, attack: 0.04, at }) }),
  wingbeat: s => { for (let i = 0; i < 5; i++) s.hiss({ from: 760, to: 380, type: 'lowpass', long: 0.07, vol: 0.13 - i * 0.02, at: i * 0.085 }) },
  'feather-found': (s, h) => [0, 1, 2, 3, 4].forEach((i, n) => s.bell(note(h, i) * 2, 0.7, 0.05, n * 0.075)),
  candle: (s, h) => [4, 2].forEach((i, n) => s.bell(note(h, i) * 2, 1.4, 0.04, n * 0.3)),
  hooves: s => { for (let i = 0; i < 7; i++) s.tone({ from: 150 - (i % 2) * 24, to: 80, long: 0.06, vol: 0.17 - i * 0.02, at: i * 0.105 }) },
  'small-snore': s => { s.tone({ type: 'triangle', from: 210, to: 270, long: 0.5, vol: 0.05, attack: 0.18, waver: [22, 0.03] }); s.tone({ from: 620, to: 430, long: 0.4, vol: 0.03, attack: 0.1, at: 0.75 }) },
  mine: s => { s.tone({ pulse: 0.3, from: 520, to: 780, long: 0.09, vol: 0.055 }); s.tone({ pulse: 0.3, from: 700, to: 480, long: 0.14, vol: 0.055, at: 0.1 }); s.hiss({ from: 1300, to: 600, long: 0.2, vol: 0.07, at: 0.28 }) },
  unfold: s => { s.hiss({ from: 2400, to: 1500, long: 0.1, vol: 0.09 }); s.hiss({ from: 1700, to: 2700, long: 0.09, vol: 0.08, at: 0.12 }) },
  blows: s => { s.hiss({ from: 500, to: 1300, type: 'lowpass', long: 1.1, vol: 0.16, attack: 0.12 }); s.tone({ from: 98, to: 74, long: 1.9, vol: 0.13, attack: 0.3, at: 0.5, waver: [2.6, 0.02] }) },
  fluke: s => { s.tone({ from: 110, to: 147, long: 1.5, vol: 0.11, attack: 0.35, waver: [2, 0.02] }); s.hiss({ from: 800, to: 260, type: 'lowpass', long: 0.7, vol: 0.16, at: 1.9, attack: 0.04 }) },
  beckon: (s, h) => { const f = note(h, h.force) * 2; s.tone({ from: f, long: 0.7, vol: 0.05, attack: 0.09, waver: [5, 0.012] }) },
  here: (s, h) => [0, 2, 4].forEach((i, n) => s.tone({ from: note(h, i) * 2, long: 1.2, vol: 0.05, attack: 0.05, at: n * 0.13 })),
  hallo: (s, h) => [0, 2, ...(h.force ? [4] : [])].forEach((i, n) => s.tone({ pulse: 0.4, from: note(h, i), to: note(h, i) * 1.01, long: 0.22, vol: 0.04, attack: 0.03, at: n * 0.2 })),
  'first-seen': (s, h) => [2, 3, 4].forEach((i, n) => s.bell(note(h, i), 0.8, 0.05, 0.3 + n * 0.11)),
}
