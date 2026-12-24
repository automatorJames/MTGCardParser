import { Ground, landsAround, tileAt } from '../world/area.ts'
import { type Encounter, type Happening, isActor, type Sim, type Speech } from '../world/sim.ts'
import { type Effect, EFFECTS, mumble } from './effects.ts'
import { Player } from './music.ts'
import { TOWN, type TrackName, TRACKS } from './score.ts'
import { loudness, Seams } from './seams.ts'
import { room, Synth } from './synth.ts'

// Listens to the world and makes its noises: what happened, who is speaking, how the player walks, and the music, which
// changes with the land and sounds as though from outside when one is within doors.

/** What there is to hear of a happening, where that isn't an effect of the same name. */
const HEARD: Partial<Record<Happening['kind'], Effect | null>> = { splash: null }
/** Heard clearly from right across a dragon's chamber. */
const CARRIES = new Set<Happening['kind']>(['snore', 'whistle', 'ah', 'sneeze', 'gate', 'tame'])

export class Sound {
  private readonly ctx = new AudioContext()
  private readonly effects: GainNode
  private readonly music: GainNode
  /** Turns the music down and dulls it, by where the player is. */
  private readonly wall: BiquadFilterNode
  private readonly far: GainNode
  private readonly echo: GainNode
  private readonly synth: Synth
  private readonly tune: Synth
  /** Each track that has been heard, with a volume of its own so that one can fade under another. */
  private readonly players = new Map<TrackName, { player: Player; synth: Synth; gain: GainNode }>()
  private readonly seams = new Seams()
  private clock = 0
  private readonly timer: number
  private readonly stop = new AbortController()
  private readonly last = new Map<Effect, number>()
  private playing = true
  private stride = 0
  private speech: Speech | null = null
  private met: Encounter | null = null
  private version = -1
  private was = ''

  constructor() {
    const { ctx } = this, squash = ctx.createDynamicsCompressor()
    squash.threshold.value = -14
    squash.ratio.value = 5
    squash.connect(ctx.destination)
    const gain = (to: AudioNode) => { const g = ctx.createGain(); g.connect(to); return g }
    this.effects = gain(squash)
    this.music = gain(squash)
    this.wall = ctx.createBiquadFilter()
    this.wall.type = 'lowpass'
    this.wall.frequency.value = 16000
    this.far = gain(this.wall)
    this.wall.connect(this.music)
    // A breath of a room round the music, and a stone one round everything down a dungeon.
    const air = gain(this.far), hall = room(ctx, 1.4)
    air.gain.value = 0.2
    hall.connect(air)
    const tune = gain(this.far)
    tune.connect(hall)
    this.tune = new Synth(ctx, tune)
    const stone = room(ctx, 1.8)
    stone.connect(this.effects)
    this.echo = gain(stone)
    this.echo.gain.value = 0
    this.synth = this.tune.at(this.effects)
    // A browser lets nothing be heard until the player has touched the page.
    const wake = () => { if (!document.hidden && ctx.state === 'suspended') void ctx.resume() }
    const { signal } = this.stop
    for (const e of ['pointerdown', 'keydown']) addEventListener(e, wake, { signal, capture: true })
    document.addEventListener('visibilitychange', () => { if (document.hidden) void ctx.suspend(); else wake() }, { signal })
    wake()
    this.timer = window.setInterval(() => this.keepPlaying(), 60)
  }

  /** How loud each is, from 0 to 1. The ear hears by ratios, so the middle of the slider is well under half. */
  apply({ music, sounds }: { music: number; sounds: number }) {
    const t = this.ctx.currentTime
    this.music.gain.setTargetAtTime(music ** 2 * 1.5, t, 0.03)
    this.effects.gain.setTargetAtTime(sounds ** 2 * 1.5, t, 0.03)
    this.playing = music > 0
  }

  private keepPlaying() {
    if (this.ctx.state !== 'running') return
    for (const [name, p] of this.players) if (!this.playing || !this.seams.levels.has(name)) p.player.rest()
    if (this.playing) for (const name of this.seams.levels.keys()) { const { player, synth } = this.voice(name); player.upTo(synth, this.ctx.currentTime + 0.25) }
  }

  private voice(name: TrackName) {
    let p = this.players.get(name)
    if (!p) {
      const gain = this.ctx.createGain()
      gain.gain.value = 0
      gain.connect(this.tune.out)
      this.players.set(name, (p = { player: new Player(TRACKS[name]), synth: this.tune.at(gain), gain }))
    }
    return p
  }

  /** Fades each track up or down by where the player is. */
  private mix(sim: Sim) {
    const t = this.ctx.currentTime, dt = Math.min(0.5, t - this.clock), { kind } = sim.area
    this.clock = t
    if (dt <= 0) return
    this.seams.step(dt, landsAround(sim.area, sim.player.x, sim.player.y), kind === 'town' || kind === 'room' ? TOWN : undefined)
    for (const [name, level] of this.seams.levels) this.voice(name).gain.gain.setTargetAtTime(loudness(level) * TRACKS[name].vol, t, 0.05)
    for (const [name, p] of this.players) if (!this.seams.levels.has(name)) p.gain.gain.setTargetAtTime(0, t, 0.05)
  }

  private play(name: Effect, vol = 1, pan = 0) {
    if (this.ctx.state !== 'running' || vol < 0.03) return
    // The same thing twice at once is only louder.
    const now = this.ctx.currentTime
    if (now - (this.last.get(name) ?? -1) < 0.05) return
    this.last.set(name, now)
    EFFECTS[name](this.from(vol, pan))
  }

  private from(vol: number, pan: number): Synth {
    const g = this.ctx.createGain(), p = this.ctx.createStereoPanner()
    g.gain.value = vol
    p.pan.value = Math.max(-0.8, Math.min(0.8, pan))
    g.connect(p)
    p.connect(this.effects)
    p.connect(this.echo)
    // Nothing lasts longer than this, and what is left standing would pile up.
    setTimeout(() => { g.disconnect(); p.disconnect() }, 4000)
    return this.synth.at(g)
  }

  react(happenings: readonly Happening[], sim: Sim) {
    const me = sim.player
    for (const h of happenings) {
      const dx = h.x - me.x, d = Math.hypot(dx, h.y - me.y), near = CARRIES.has(h.kind) ? Math.max(0.12, 1 - d / 34) : Math.max(0, 1 - d / 13), pan = dx / 9
      if (h.kind === 'splash') this.play(h.force > 4 ? 'splash' : 'slop', near, pan)
      const name = h.kind in HEARD ? HEARD[h.kind] : h.kind
      if (name && name in EFFECTS) this.play(name as Effect, near, pan)
    }
  }

  frame(sim: Sim) {
    if (this.version !== sim.version) this.enter(sim)
    this.mix(sim)
    const den = sim.area.den, t = this.ctx.currentTime
    if (den) {
      // Her snoring is what one has to listen to, so the music leaves off at her door.
      const near = Math.max(0, Math.min(1, (sim.player.y - den.threshold + 1) / 5))
      this.far.gain.setTargetAtTime(den.dragon.tame ? 0.4 : 0.05 + near * 0.45, t, 0.4)
    }
    if (sim.encounter !== this.met) {
      this.met = sim.encounter
      if (this.met) this.play(this.met.how === 'loot' ? 'loot' : this.met.how === 'challenge' ? 'duel' : 'caught')
    }
    if (sim.speech !== this.speech) {
      this.speech = sim.speech
      const s = this.speech
      if (s && isActor(s.of)) mumble(this.from(0.8, (s.of.x - sim.player.x) / 9), s.text, 210 + ((s.of.variant * 73 + s.of.id * 31) % 260))
      else if (s && 'piece' in s.of && s.of.piece === 'dragon' && den?.dragon.tame && s.text.startsWith('Mm')) mumble(this.from(1.4, 0), s.text, 105)
      else if (s && !isActor(s.of) && s.of.piece !== 'chest' && s.of.piece !== 'cat' && !(s.of.piece === 'dragon')) this.play('read')
    }
    const { stride } = sim.player
    if (stride - this.stride > 0.8 || stride < this.stride) {
      if (stride > this.stride) this.play(this.step(sim), 0.55 + Math.random() * 0.25)
      this.stride = stride
    }
  }

  private step(sim: Sim): Effect {
    if (sim.wading) return 'wade'
    if (sim.area.kind === 'dungeon') return 'stone'
    if (sim.area.kind === 'room') return 'boards'
    const g = sim.area.ground[tileAt(sim.area, sim.player.x, sim.player.y)]
    return g === Ground.Bridge ? 'boards' : g === Ground.Road ? 'road' : 'grass'
  }

  private enter(sim: Sim) {
    const { kind } = sim.area, t = this.ctx.currentTime
    const [loud, clear, echo] = { world: [1, 16000, 0], town: [1, 16000, 0], room: [0.6, 1500, 0.05], dungeon: [0.5, 750, 0.4] }[kind]
    this.far.gain.setTargetAtTime(loud, t, 0.25)
    this.wall.frequency.setTargetAtTime(clear, t, 0.25)
    this.echo.gain.setTargetAtTime(echo, t, 0.1)
    if (this.was) this.play(kind === 'dungeon' ? 'descend' : kind === 'room' || this.was === 'room' ? 'door' : 'arrive')
    this.was = kind
    this.version = sim.version
    this.stride = sim.player.stride
  }

  dispose() {
    clearInterval(this.timer)
    this.stop.abort()
    void this.ctx.close()
  }
}
