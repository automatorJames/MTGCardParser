import type { Noises } from './index.ts'

/** The seven ribs of the whale, lowest first. */
const RIBS = [220, 262, 294, 330, 392, 440, 523]
const knock = (f: number, vol: number) => (s: Parameters<Noises[string]>[0], at = 0) => { s.tone({ type: 'triangle', from: f, to: f * 0.8, long: 0.09, vol, at }); s.hiss({ from: f * 4, to: f * 2, long: 0.03, vol: vol * 0.5, at }) }

/** The small places off the road, and what is hidden in them (world/nooks). */
export const NOOKS: Noises = {
  // Three notes that ask something, and one that answers.
  nookfound: s => { [523, 659, 587].forEach((f, i) => s.bell(f, 0.9, 0.1, i * 0.13)); s.bell(880, 1.6, 0.12, 0.5) },
  uncover: s => { [392, 523, 659, 784, 1047].forEach((f, i) => s.bell(f, 0.8, 0.1, 0.42 + i * 0.07)); s.tone({ type: 'square', from: 180, to: 520, long: 0.09, vol: 0.05, at: 0.38 }) },
  ahem: s => { for (const [at, long] of [[0, 0.09], [0.17, 0.2]]) s.voice({ from: 150, to: 118, long, vol: 0.2, at, bands: [[620, 520, 6, 1], [1150, 1000, 8, 0.6]] }) },
  // Stone over gravel, on tiptoe.
  grate: s => { s.hiss({ from: 420, to: 260, q: 2.5, long: 0.16, vol: 0.09 }); s.hiss({ from: 1500, to: 900, q: 3, long: 0.07, vol: 0.05, at: 0.05 }) },
  plinth: s => { knock(620, 0.12)(s); knock(560, 0.09)(s, 0.12) },
  crabclack: s => { knock(1250, 0.14)(s); knock(1500, 0.09)(s, 0.06) },
  // Bone, and a long way inside it.
  rib: (s, h) => { const f = RIBS[Math.max(0, Math.min(6, Math.round(h.force ?? 1) - 1))]; s.tone({ type: 'triangle', from: f, long: 1.5, vol: 0.2, attack: 0.006 }); s.tone({ from: f * 2.76, long: 0.35, vol: 0.06 }); s.tone({ from: f / 2, long: 1.9, vol: 0.1, attack: 0.05 }); s.hiss({ from: 900, to: 400, long: 0.05, vol: 0.09 }) },
  whalesong: s => {
    s.tone({ from: 98, to: 164, long: 3.4, vol: 0.2, attack: 0.9, waver: [4.2, 0.03] }); s.tone({ from: 392, to: 262, long: 2.6, vol: 0.09, attack: 0.7, at: 2.6, waver: [5, 0.03] })
    s.tone({ from: 147, to: 110, long: 4, vol: 0.18, attack: 1.1, at: 4.6, waver: [3.6, 0.025] }); s.tone({ from: 330, to: 494, long: 2.2, vol: 0.08, attack: 0.6, at: 7.8, waver: [5.4, 0.03] }); s.tone({ from: 494, to: 294, long: 3.4, vol: 0.08, attack: 0.4, at: 9.9, waver: [4.6, 0.03] })
  },
  shipbell: s => { for (const at of [0, 0.26]) { s.bell(988, 2.2, 0.16, at); s.tone({ from: 1482, long: 1.1, vol: 0.05, at }) } },
  stairdown: s => { for (let i = 0; i < 4; i++) { s.tone({ from: 150 - i * 12, to: 70, long: 0.1, vol: 0.18 - i * 0.03, at: i * 0.17 }); s.hiss({ from: 700 - i * 90, to: 300, long: 0.06, vol: 0.06, at: i * 0.17 }) } },
  doorbell: s => { [1568, 1319, 1568, 1319, 1568].forEach((f, i) => s.bell(f, 0.4, 0.1 - i * 0.012, i * 0.09)) },
  tinhat: s => { s.tone({ type: 'sawtooth', from: 780, to: 1320, long: 0.16, vol: 0.05, soft: 2400 }); s.tone({ type: 'triangle', from: 1900, to: 1750, long: 0.3, vol: 0.09, at: 0.18 }); s.tone({ type: 'sawtooth', from: 1200, to: 760, long: 0.14, vol: 0.04, at: 1.0, soft: 2400 }); s.tone({ type: 'triangle', from: 1500, to: 1400, long: 0.2, vol: 0.08, at: 1.14 }) },
  boneknock: s => { knock(300, 0.24)(s); s.tone({ from: 147, long: 2.2, vol: 0.12, attack: 0.12, at: 0.12 }); s.tone({ from: 220, long: 1.8, vol: 0.06, attack: 0.2, at: 0.3 }) },
  tentflap: s => { s.hiss({ from: 700, to: 1700, q: 0.8, long: 0.16, vol: 0.12, attack: 0.03 }); s.hiss({ from: 1500, to: 500, q: 0.8, long: 0.2, vol: 0.09, at: 0.2, attack: 0.03 }) },
  sitdown: s => { s.hiss({ from: 900, to: 400, q: 0.7, long: 0.22, vol: 0.1, attack: 0.04 }); s.bell(2093, 0.3, 0.05, 0.3); s.bell(1976, 0.25, 0.03, 0.42) },
  moontouch: s => { [659, 988, 1319].forEach((f, i) => s.tone({ from: f, to: f * 1.004, long: 2.4, vol: 0.07, attack: 0.25, at: i * 0.16, waver: [3, 0.006] })); s.voice({ from: 320, to: 210, long: 0.9, vol: 0.05, at: 0.9, bands: [[700, 420, 5, 1]] }) },
  stoneslide: s => { s.hiss({ from: 260, to: 180, q: 1.6, long: 0.7, vol: 0.2, attack: 0.08 }); s.tone({ from: 90, to: 60, long: 0.25, vol: 0.2, at: 0.68 }) },
}
