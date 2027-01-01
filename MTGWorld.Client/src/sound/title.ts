import { hasMusic, settings } from '../settings.ts'
import { Clock } from './clock.ts'
import { Player } from './music.ts'
import { pieceOf } from './pieces.ts'
import { LANDS } from './score.ts'
import { room, Synth } from './synth.ts'

// The music of the title: that of the land whose color is picked, as it is by day. A color picked anew fades into the next one's.

/** How long the one takes to give way to the other, in seconds; and how long the last one takes to go as the game begins. */
const CROSS = 0.5, OUT = 0.35
interface Voice { player: Player; hands: [Synth, Synth]; gain: GainNode; clock: Clock; written: number; gone: number }

export class TitleMusic {
  private readonly ctx = new AudioContext()
  private readonly all: GainNode
  private readonly tune: Synth
  private readonly voices = new Map<number, Voice>()
  private color: number | null = null
  private hushed = false
  private readonly timer: number
  private readonly unheard: () => void
  private readonly stop = new AbortController()

  constructor() {
    const { ctx } = this, squash = ctx.createDynamicsCompressor()
    squash.threshold.value = -14; squash.ratio.value = 5
    squash.connect(ctx.destination)
    this.all = ctx.createGain()
    this.all.gain.value = 0
    this.all.connect(squash)
    const near = ctx.createGain(), air = ctx.createGain(), hall = room(ctx, 1.4)
    near.connect(this.all); air.gain.value = 0.2; hall.connect(air); air.connect(this.all); near.connect(hall)
    this.tune = new Synth(ctx, near)
    // A browser lets nothing be heard until somebody has touched the page.
    const wake = () => { if (!document.hidden && ctx.state === 'suspended') ctx.resume().catch(() => {}) }, { signal } = this.stop
    for (const e of ['pointerdown', 'keydown']) addEventListener(e, wake, { signal, capture: true })
    document.addEventListener('visibilitychange', () => { if (document.hidden) ctx.suspend().catch(() => {}); else wake() }, { signal })
    wake()
    this.unheard = settings.subscribe(() => this.apply())
    this.apply()
    this.timer = window.setInterval(() => this.write(), 60)
  }

  /** Has it be still while a match is played, or heard again. */
  hush(on: boolean) { this.hushed = on; this.apply() }

  private apply() { const s = settings.get(); this.all.gain.setTargetAtTime(hasMusic(s) && !this.hushed ? s.music ** 2 * 1.5 : 0, this.ctx.currentTime, 0.05) }

  /** Has the music of a color be heard from now on. */
  play(color: number) {
    if (color === this.color) return
    const t = this.ctx.currentTime
    this.color = color
    for (const [c, v] of this.voices) if (c !== color) { v.gain.gain.setTargetAtTime(0, t, CROSS / 3); v.gone = t + CROSS * 2 }
    let v = this.voices.get(color)
    if (!v) {
      const track = pieceOf(LANDS[color]), gain = this.ctx.createGain(), clock = new Clock(), hand = (vol: number) => { const g = this.ctx.createGain(); g.gain.value = vol; g.connect(gain); return this.tune.at(g) }
      gain.gain.value = 0; gain.connect(this.tune.out)
      clock.tempo = track.tempo
      this.voices.set(color, (v = { player: new Player(track), hands: [hand(track.vol), hand(track.night.vol)], gain, clock, written: 0, gone: Infinity }))
    }
    if (v.gone <= t) v.player.rest()
    v.gone = Infinity
    v.gain.gain.setTargetAtTime(1, t, CROSS / 3)
    this.write()
  }

  private write() {
    if (this.ctx.state !== 'running') return
    const t = this.ctx.currentTime
    for (const v of this.voices.values()) if (v.gone > t) { v.written = Math.max(v.written, t + 0.25); v.player.upTo(v.hands, v.clock, v.written, false) }
  }

  /** What is being played, for whoever looks into it. */
  get piece() { return this.color === null ? null : LANDS[this.color] }
  get running() { return this.ctx.state === 'running' }

  dispose() {
    clearInterval(this.timer)
    this.stop.abort()
    this.unheard()
    this.all.gain.setTargetAtTime(0, this.ctx.currentTime, OUT / 3)
    setTimeout(() => void this.ctx.close(), OUT * 1000 + 100)
  }
}
