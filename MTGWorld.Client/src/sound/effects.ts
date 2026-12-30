import type { Gait } from '../gaits.ts'
import type { TrackName } from './score.ts'
import type { Synth } from './synth.ts'
import { ROW } from '../world/sim/types.ts'

// What each thing sounds like: small, round and a bit silly.

const C = 523.25, note = (n: number) => C * 2 ** (n / 12), any = (a: number, b: number) => a + Math.random() * (b - a)

/** A hop, and the higher the more have gone before it without a pause, up to an octave. */
export const hop = (s: Synth, chain: number) => { const up = 2 ** ([0, 2, 4, 7, 9, 12][Math.min(ROW, chain)] / 12); s.tone({ from: 300 * up, to: 720 * up, long: 0.17, vol: 0.17 / up ** 0.4, attack: 0.01 }) }

/** Sounds one note, v times as loud as it is written; over is what else there is in the chord, the next two notes up. */
type Blade = (s: Synth, f: number, v: number, over: readonly number[]) => void
/**
 * A blade with an old game machine in it, and in each land another machine. All are short and soft of edge, so that many
 * can follow close on one another, and none is bright. The number is what makes them equally loud to the ear, which is
 * measured (README).
 */
export const BLADES: Record<TrackName, [even: number, Blade]> = {
  // Round and hollow.
  glade: [0.7, (s, f, v) => { s.tone({ type: 'square', from: f, long: 0.11, vol: 0.09 * v, attack: 0.012, soft: 1500, held: true }); s.tone({ type: 'triangle', from: f / 2, long: 0.1, vol: 0.055 * v, attack: 0.014, held: true }) }],
  // Tongued twice, as a bugle is.
  parade: [1.1, (s, f, v) => { for (const [at, long, vol] of [[0, 0.04, 0.07], [0.048, 0.085, 0.09]]) s.tone({ pulse: 0.25, from: f, long, vol: vol * v, attack: 0.01, soft: 1700, held: true, at }) }],
  // A drop: up to the note, and it wobbles.
  tide: [0.7, (s, f, v) => { s.tone({ type: 'triangle', from: f * 0.92, to: f, long: 0.045, vol: 0.09 * v, attack: 0.014, held: true }); s.tone({ type: 'triangle', from: f, long: 0.12, vol: 0.13 * v, attack: 0.014, held: true, at: 0.03, waver: [17, 0.018] }) }],
  // Thin and low, and not quite steady on its feet.
  tiptoe: [1.33, (s, f, v) => { s.tone({ pulse: 0.125, from: f / 2, to: (f / 2) * 0.975, long: 0.12, vol: 0.12 * v, attack: 0.014, soft: 1300, held: true, waver: [24, 0.012] }) }],
  // A fuzzy one, with something of a bass.
  jig: [1.12, (s, f, v) => { s.tone({ type: 'sawtooth', from: f, long: 0.1, vol: 0.09 * v, attack: 0.01, soft: 1200, held: true }); s.tone({ type: 'square', from: f / 2, long: 0.09, vol: 0.05 * v, attack: 0.01, soft: 900, held: true }) }],
  // It comes back from over the moor.
  heath: [1, (s, f, v) => { for (const [at, vol] of [[0, 0.12], [0.085, 0.045]]) s.tone({ type: 'triangle', from: f, long: 0.075, vol: vol * v, attack: 0.013, held: true, at }) }],
  // Two a hair apart, which beat against each other.
  flats: [0.87, (s, f, v) => { for (const off of [0.994, 1.007]) s.tone({ type: 'square', from: f * off, long: 0.13, vol: 0.06 * v, attack: 0.025, soft: 800, held: true }) }],
  // A ratchet.
  clockwork: [1.4, (s, f, v) => { for (let i = 0; i < 3; i++) s.tone({ pulse: 0.25, from: f, long: 0.034, vol: (0.1 - i * 0.022) * v, attack: 0.01, soft: 1500, held: true, at: i * 0.04 }) }],
  // What a machine with one voice does for a chord: all its notes, one after another.
  automata: [0.79, (s, f, v, over) => { [f, ...over].forEach((g, i) => s.tone({ pulse: 0.5, from: g, long: 0.04, vol: (0.09 - i * 0.014) * v, attack: 0.01, soft: 1500, held: true, at: i * 0.034 })) }],
  // Nobody draws one in a town.
  wander: [0.7, (s, f, v) => BLADES.glade[1](s, f, v, [])],
}
/** The player's blow, in the manner of a land. */
export const slash = (s: Synth, land: TrackName, f: number, over: readonly number[] = []) => { const [even, play] = BLADES[land]; play(s, f, even, over) }

export const EFFECTS = {
  grass: s => s.hiss({ from: any(900, 1300), q: 0.8, long: 0.07, vol: 0.13, attack: 0.012 }),
  road: s => { s.hiss({ from: any(1700, 2300), q: 1.5, long: 0.04, vol: 0.07 }); s.tone({ from: any(150, 180), to: 90, long: 0.05, vol: 0.09 }) },
  boards: s => { s.tone({ from: any(190, 230), to: 120, long: 0.08, vol: 0.16 }); s.hiss({ from: 700, q: 2, long: 0.04, vol: 0.05 }) },
  stone: s => { s.tone({ from: any(420, 520), to: 260, long: 0.05, vol: 0.07 }); s.hiss({ from: 2600, q: 2, long: 0.035, vol: 0.06 }) },
  // The left foot in water, low, and the right, high: always the same two, and as loud as each other.
  blorp: s => { s.tone({ from: 125, to: 270, long: 0.14, vol: 0.2, attack: 0.012 }); s.hiss({ from: 420, to: 700, q: 1.4, long: 0.11, vol: 0.2, attack: 0.025 }) },
  shlup: s => { s.tone({ from: 290, to: 610, long: 0.12, vol: 0.13, attack: 0.012 }); s.hiss({ from: 900, to: 1700, q: 1.6, long: 0.11, vol: 0.26, attack: 0.025 }) },
  jump: s => hop(s, 0),
  land: s => { s.tone({ from: 170, to: 70, long: 0.1, vol: 0.22 }); s.hiss({ from: 700, q: 0.7, long: 0.07, vol: 0.07 }) },
  swing: s => slash(s, 'glade', C),
  // A coconut.
  hit: s => { s.tone({ from: 640, to: 210, long: 0.13, vol: 0.32 }); s.tone({ type: 'square', from: 960, to: 420, long: 0.05, vol: 0.06 }); s.hiss({ from: 1800, long: 0.05, vol: 0.14 }) },
  // A rubber ball that is glad to be asked.
  bounce: s => { s.tone({ from: 170, to: 620, long: 0.16, vol: 0.26, attack: 0.008 }); s.tone({ from: 330, to: 900, long: 0.13, vol: 0.13, at: 0.1, attack: 0.01, waver: [26, 0.05] }) },
  block: s => { s.tone({ from: 1850, long: 0.22, vol: 0.1 }); s.tone({ from: 2790, long: 0.14, vol: 0.06 }) },
  parry: s => { [0, 4, 7, 12, 16].forEach((n, i) => s.bell(note(n + 12), 0.5, 0.12, i * 0.035)); s.hiss({ from: 5000, q: 2, long: 0.12, vol: 0.12 }) },
  die: s => { s.tone({ from: 700, to: 1500, long: 0.07, vol: 0.18 }); s.hiss({ from: 1400, to: 500, q: 0.8, long: 0.22, vol: 0.16, at: 0.05 }) },
  pop: s => { s.tone({ type: 'triangle', from: 220, to: 880, long: 0.16, vol: 0.28 }); s.tone({ type: 'triangle', from: 880, to: 392, long: 0.2, vol: 0.22, at: 0.15 }); s.hiss({ from: 2500, q: 0.6, long: 0.16, vol: 0.16 }) },
  // An ambush, whoever's it is: a quick step up to two notes that rub, tongued twice. Nothing else has them, and it is the same every time.
  ambush: s => { s.tone({ pulse: 0.25, from: note(-1), to: note(6), long: 0.06, vol: 0.11, attack: 0.008, soft: 2400, held: true }); for (const [at, long, vol] of [[0.065, 0.07, 0.11], [0.15, 0.2, 0.125]]) for (const n of [6, 11.95]) s.tone({ pulse: 0.25, from: note(n), long, vol, attack: 0.008, soft: 2400, held: true, at }) },
  // Feet that catch on something.
  stumble: s => { s.tone({ from: 260, to: 120, long: 0.09, vol: 0.14 }); s.hiss({ from: 800, q: 0.8, long: 0.1, vol: 0.1, attack: 0.015, at: 0.04 }) },
  rustle: s => { for (const at of [0, 0.07, 0.15]) s.hiss({ from: any(2600, 3800), q: 1, long: 0.06, vol: 0.07, attack: 0.015, at }) },
  notice: s => { s.tone({ type: 'triangle', from: note(7), long: 0.09, vol: 0.15 }); s.tone({ type: 'triangle', from: note(14), long: 0.22, vol: 0.17, at: 0.09 }) },
  surge: s => { for (let i = 0; i < 4; i++) s.tone({ from: 180 + i * 45, to: 130 + i * 40, long: 0.06, vol: 0.13, at: i * 0.055 }) },
  // Tee hee.
  caught: s => { [[12, 0], [9, 0.13], [14, 0.3], [10, 0.42]].forEach(([n, at]) => s.tone({ type: 'triangle', from: note(n) * 1.06, to: note(n) * 0.94, long: 0.11, vol: 0.2, at })) },
  loot: s => [0, 4, 7, 11, 12].forEach((n, i) => s.bell(note(n + 7), 0.7, 0.14, i * 0.07)),
  duel: s => { s.tone({ type: 'triangle', from: note(-5), long: 0.16, vol: 0.2 }); s.tone({ type: 'triangle', from: note(0), long: 0.3, vol: 0.22, at: 0.14 }) },
  splash: s => { s.hiss({ from: 2400, to: 500, q: 0.7, long: 0.4, vol: 0.3, attack: 0.01 }); for (let i = 0; i < 5; i++) s.tone({ from: any(500, 900), to: any(1100, 1700), long: 0.07, vol: 0.08, at: 0.12 + i * 0.06 }) },
  slop: s => { s.hiss({ from: 1100, to: 500, long: 0.16, vol: 0.14 }); s.tone({ from: 420, to: 760, long: 0.08, vol: 0.08, at: 0.05 }) },
  fume: s => [0, 0.1, 0.22].forEach((at, i) => s.tone({ type: 'sawtooth', from: 150 - i * 12, to: 105, long: 0.1, vol: 0.09, at, attack: 0.02 })),
  stamp: s => s.tone({ from: 130, to: 60, long: 0.09, vol: 0.25 }),
  // A slide whistle, and the floor.
  trip: s => { s.tone({ from: 1150, to: 330, long: 0.42, vol: 0.13, attack: 0.03, waver: [9, 0.02] }); s.tone({ from: 160, to: 60, long: 0.12, vol: 0.28, at: 0.42 }) },
  bolt: s => { s.tone({ from: 380, to: 2300, long: 0.38, vol: 0.14, attack: 0.02 }); s.hiss({ from: 700, to: 4000, long: 0.35, vol: 0.14 }) },
  escape: s => { s.tone({ from: note(4), long: 0.16, vol: 0.12 }); s.tone({ from: note(0), to: note(-4), long: 0.4, vol: 0.13, at: 0.17, waver: [6, 0.02] }) },
  squeeze: s => { for (let i = 0; i < 3; i++) s.tone({ type: 'triangle', from: any(700, 850), to: any(1000, 1250), long: 0.09, vol: 0.09, at: i * 0.11, attack: 0.02 }) },
  wriggle: s => { s.hiss({ from: any(2200, 3400), q: 1, long: 0.08, vol: 0.09 }); s.tone({ from: any(600, 750), to: any(850, 1000), long: 0.06, vol: 0.05 }) },
  phew: s => { s.hiss({ from: 1500, to: 600, q: 1, long: 0.28, vol: 0.12, attack: 0.05 }); s.tone({ from: note(12), to: note(16), long: 0.14, vol: 0.1, at: 0.22 }) },
  fall: s => s.tone({ from: 950, to: 160, long: 0.5, vol: 0.17, waver: [8, 0.02] }),
  chest: s => { creak(s, 260, 420); [0, 4, 7, 12, 7, 12, 16].forEach((n, i) => s.bell(note(n), 0.9, 0.15, 0.24 + i * 0.075)) },
  shut: s => { creak(s, 400, 250); s.tone({ from: 150, to: 70, long: 0.12, vol: 0.3, at: 0.2 }) },
  purr: s => { for (let i = 0; i < 2; i++) for (let n = 0; n < 9; n++) s.tone({ type: 'triangle', from: i ? 62 : 74, long: 0.05, vol: 0.2, at: i * 0.55 + n * 0.052, attack: 0.015 }) },
  read: s => s.hiss({ from: 1800, to: 3600, q: 0.8, long: 0.16, vol: 0.08, attack: 0.05 }),
  door: s => { creak(s, 220, 330); s.tone({ from: 900, long: 0.05, vol: 0.06, at: 0.02 }); s.tone({ from: 120, to: 70, long: 0.12, vol: 0.2, at: 0.22 }) },
  arrive: s => [0, 7, 12].forEach((n, i) => s.bell(note(n - 5), 0.6, 0.1, i * 0.09)),
  descend: s => [7, 3, 0, -5].forEach((n, i) => s.tone({ type: 'triangle', from: note(n - 12), long: 0.45, vol: 0.13, at: i * 0.13 })),
  kindle: s => { s.hiss({ from: 400, to: 1500, q: 0.7, long: 0.32, vol: 0.14, attack: 0.05 }); s.tone({ from: 200, to: 330, long: 0.16, vol: 0.06, attack: 0.04 }) },
  lit: s => { s.hiss({ from: 300, to: 2200, q: 0.6, long: 0.55, vol: 0.28, attack: 0.05 }); [0, 7, 12].forEach((n, i) => s.bell(note(n), 0.8, 0.13, 0.1 + i * 0.08)) },
  gate: s => { for (let i = 0; i < 9; i++) s.tone({ type: 'triangle', from: any(85, 105), to: 60, long: 0.12, vol: 0.24, at: i * 0.12 }); s.hiss({ from: 260, q: 0.8, long: 1.1, vol: 0.2, attack: 0.1 }); s.tone({ from: 90, to: 42, long: 0.4, vol: 0.4, at: 1.1 }) },
  smash: s => { s.hiss({ from: 3200, to: 1200, q: 0.8, long: 0.14, vol: 0.22 }); for (let i = 0; i < 6; i++) s.tone({ from: any(1300, 2900), long: 0.07, vol: 0.06, at: 0.02 + i * 0.035 }) },
  jingle: s => { for (let i = 0; i < 3; i++) s.tone({ from: any(2600, 4200), long: 0.12, vol: 0.045, at: i * 0.035 }) },
  // In through the nose, and out with a flutter of the lips. The last one before she stops goes out on a whistle.
  snore: s => { s.hiss({ from: 170, to: 330, q: 3, long: 0.42, vol: 0.75, attack: 0.2 }); rattle(s, 62, 0.4, 0.2); s.hiss({ from: 420, to: 200, q: 1.2, long: 0.42, vol: 0.2, attack: 0.08, at: 0.48 }) },
  whistle: s => { s.hiss({ from: 170, to: 330, q: 3, long: 0.42, vol: 0.75, attack: 0.2 }); rattle(s, 62, 0.4, 0.2); s.tone({ from: 1050, to: 620, long: 0.5, vol: 0.14, attack: 0.09, at: 0.46, waver: [7, 0.025] }) },
  hush: s => s.tone({ from: 330, to: 262, long: 0.16, vol: 0.05, attack: 0.03 }),
  ah: s => { s.tone({ type: 'triangle', from: 210, to: 330, long: 0.32, vol: 0.24, attack: 0.06 }); s.hiss({ from: 600, to: 1500, long: 0.3, vol: 0.12, attack: 0.1 }) },
  sneeze: s => { s.tone({ type: 'sawtooth', from: 520, to: 90, long: 0.35, vol: 0.22 }); s.hiss({ from: 2600, to: 280, q: 0.5, long: 0.9, vol: 0.6, attack: 0.01 }); s.tone({ from: 120, to: 45, long: 0.5, vol: 0.5 }); s.tone({ from: 700, to: 1500, long: 0.7, vol: 0.09, at: 0.12, waver: [11, 0.04] }) },
  // Over it, and the heels come together.
  clear: s => { s.bell(note(7), 0.32, 0.055); s.bell(note(12), 0.42, 0.065, 0.055) },
  // Into a rock, and what one says to that.
  oof: s => {
    s.tone({ from: 190, to: 75, long: 0.09, vol: 0.2 })
    // "Oo", the breath knocked out of it, and the lips closing on an "f".
    s.voice({ from: 245, to: 128, long: 0.21, vol: 0.62, at: 0.02, bands: [[470, 310, 5, 1], [980, 720, 7, 0.55], [2500, 2300, 9, 0.1]] })
    s.hiss({ from: 5200, to: 3600, q: 0.7, long: 0.12, vol: 0.075, at: 0.19, attack: 0.035 })
  },
  // Oh, forget it.
  quit: s => { s.tone({ type: 'triangle', from: note(2), to: note(1), long: 0.1, vol: 0.13 }); s.tone({ type: 'triangle', from: note(-2), to: note(-7), long: 0.26, vol: 0.14, at: 0.11 }) },
  tame: s => [0, 4, 7, 9, 12].forEach((n, i) => s.bell(note(n - 5), 1.1, 0.12, i * 0.12)),
} satisfies Record<string, (s: Synth) => void>

export type Effect = keyof typeof EFFECTS

function creak(s: Synth, from: number, to: number) {
  for (let i = 0; i < 6; i++) s.tone({ type: 'triangle', from: from + ((to - from) * i) / 6, long: 0.045, vol: 0.09, at: i * 0.034, attack: 0.008 })
}
function rattle(s: Synth, f: number, long: number, vol: number) {
  for (let t = 0; t < long; t += 0.045) s.tone({ type: 'triangle', from: f, long: 0.045, vol: vol * Math.sin((t / long) * Math.PI), at: t, attack: 0.012 })
}

/** Someone talking: a few quick notes in a voice of their own, more of them the more they say, and never many. */
export function mumble(s: Synth, text: string, pitch: number) {
  // (Whoever is being spoken to and hasn't an answer yet says nothing, and nothing is no note.)
  if (!text) return
  const n = Math.max(2, Math.min(5, Math.round(text.length / 16)))
  for (let i = 0; i < n; i++) {
    const c = text.charCodeAt(Math.floor((i / n) * text.length)), f = pitch * 2 ** (((c % 7) - 3 + (i === n - 1 ? (text.endsWith('?') ? 5 : -2) : 0)) / 12)
    s.tone({ type: 'triangle', from: f * 1.22, to: f, long: 0.05, vol: 0.2, at: i * 0.062, attack: 0.003 })
    s.hiss({ from: f * 6, q: 1.2, long: 0.014, vol: 0.05, at: i * 0.062, attack: 0.002 })
  }
}

/** What each manner of walking adds to the sound of the ground: a hint of what it is like, and no more. */
export const TREADS: Partial<Record<Gait, (s: Synth, firm: boolean, left: boolean) => void>> = {
  // Half a boot, half a snare.
  march: (s, firm) => { s.hiss({ from: 2500, q: 0.8, long: firm ? 0.085 : 0.055, vol: 0.06 }); s.tone({ type: 'triangle', from: 215, to: 165, long: 0.045, vol: 0.035 }) },
  // The wash of a small wave.
  sway: s => s.hiss({ from: 600, to: 1500, q: 0.9, long: 0.15, vol: 0.075, attack: 0.05 }),
  // A thud, and a scuff.
  shamble: (s, firm) => { if (firm) s.tone({ from: 125, to: 72, long: 0.09, vol: 0.1 }); else s.hiss({ from: 480, to: 1050, q: 1, long: 0.17, vol: 0.15, attack: 0.06 }) },
  // A tooth of a wheel going by.
  tick: (s, firm, left) => s.tone({ type: 'triangle', from: left ? 1180 : 980, long: 0.022, vol: firm ? 0.05 : 0.036 }),
  // Clogs.
  skip: (s, firm, left) => s.tone({ from: left ? 540 : 640, to: left ? 400 : 480, long: 0.045, vol: firm ? 0.055 : 0.042 }),
  prance: (s, _, left) => { s.tone({ from: left ? 780 : 920, long: 0.04, vol: 0.035 }); s.hiss({ from: 3400, q: 1.4, long: 0.03, vol: 0.05 }) },
}

/** And what is heard at the height of its flourish. */
export const FLOURISHES: Partial<Record<Gait, (s: Synth) => void>> = {
  // Heel against heel.
  prance: s => { for (const [f, at] of [[1250, 0], [1620, 0.032]]) s.tone({ from: f, to: f * 0.72, long: 0.035, vol: 0.12, at }); s.hiss({ from: 3200, q: 2, long: 0.025, vol: 0.1 }) },
  stroll: s => s.tone({ type: 'triangle', from: 620, to: 1040, long: 0.09, vol: 0.075, attack: 0.012 }),
  // A flam on the drum.
  march: s => { for (const [vol, at] of [[0.06, 0], [0.13, 0.03]]) s.hiss({ from: 2400, q: 0.7, long: 0.11, vol, at }); s.tone({ type: 'triangle', from: 220, to: 170, long: 0.06, vol: 0.07, at: 0.03 }) },
  sway: s => s.hiss({ from: 520, to: 1700, q: 1, long: 0.4, vol: 0.12, attack: 0.14 }),
  // The key.
  tick: s => { for (let i = 0; i < 5; i++) s.tone({ type: 'triangle', from: 620 * 2 ** (i / 6), long: 0.03, vol: 0.07, at: i * 0.06 }) },
  // Who's there?
  shamble: s => { for (const [f, at] of [[622, 0], [659, 0.11]]) s.tone({ type: 'triangle', from: f, long: 0.07, vol: 0.075, at }) },
  // Hup!
  skip: s => { s.voice({ from: 260, to: 390, long: 0.1, vol: 0.2, bands: [[620, 520, 5, 1], [1150, 1000, 7, 0.5]] }) },
}
