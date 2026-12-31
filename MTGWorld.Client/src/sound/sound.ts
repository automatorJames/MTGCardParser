import { NOISES } from './noises/index.ts'
import { Arpeggio, tonesOf } from './slash.ts'
import { Ground, landsAround, tileAt } from '../world/area.ts'
import { type Feet, nudge, type Pulse } from '../feet.ts'
import { WALKS } from '../gaits.ts'
import { type Encounter, type Happening, isActor, type Sim, type Speech } from '../world/sim.ts'
import { type Effect, EFFECTS, FLOURISHES, mumble, TREADS, hop, slash } from './effects.ts'
import { Clock, halves, swing } from './clock.ts'
import { Player } from './music.ts'
import { Hard } from './hard.ts'
import { kindOf } from './kinds.ts'
import { type PieceName, pieceOf } from './pieces.ts'
import { QUIET } from './quiet.ts'
import { LANDS, TOWN, type TrackName } from './score.ts'
import { loudness, Seams } from './seams.ts'
import type { Market } from '../world/systems/market.ts'
import { type Grade, homeOf } from './showdown.ts'
import { cadence, EVEN, sting } from './stings.ts'
import { room, Synth } from './synth.ts'
import { keepTime } from '../beat.ts'

// Listens to the world and makes its noises: what happened, who is speaking, how the player walks, and the music, which
// changes with the land, is another within doors and over whatever one sits down to, and stops for a duel.

/** What there is to hear of a happening, where that isn't an effect of the same name. */
const HEARD: Partial<Record<Happening['kind'], Effect | null>> = { splash: null }
/** Heard clearly from right across a dragon's chamber. */
const CARRIES = new Set<Happening['kind']>(['snore', 'whistle', 'ah', 'sneeze', 'gate', 'tame', 'peal', 'flood', 'drain'])

/** How long a key takes to be felt as down and to reach the game, in seconds. */
const ANSWER = 0.02
/** How fast the music changes where it does so at once: the last piece is all but gone in three times the first, and the new one is there before its first note, which falls after the third. In seconds. */
const CUT = { fall: 0.1, rise: 0.02, first: 0.1 }
/** How much of the way to the next piece's tempo the clock goes each time it is seen to, some sixteen times a second: it is there as the last piece is gone. */
const GLIDE = 0.2
/** How loud the hard drum and bass are over a quiet piece, as at night or in a room, beside what they are over a land's tune. */
const HUSHED = 0.45
/** How many beats somebody's own flourish lasts, before the showdown's tune comes in. */
const STING = 2

/** Who sits down with the player: whose deck they play, how strong they are, what they look like if that is known, and which of a kind they are, or where on the server the duel is begun, if it is somebody in particular. */
export interface Opponent { deck: string; strength: number; look?: string; name?: string; place?: string; by?: string }
/** Whether they hold a pass, a keep, the end of a dungeon or a key in one. */
const holds = (o: Opponent) => !!o.by?.startsWith('/guardians/') || /\/(boss|turnkey\d)$/.test(o.place ?? '')

export class Sound {
  private readonly ctx = new AudioContext()
  private readonly effects: GainNode
  private readonly music: GainNode
  /** Turns the music down and dulls it, by where the player is. */
  private readonly wall: BiquadFilterNode
  private readonly far: GainNode
  /** Shut while the player sits at a duel, whatever else would turn the music up or down. */
  private readonly gate: GainNode
  private readonly echo: GainNode
  private readonly synth: Synth
  private readonly tune: Synth
  /** Each track that has been heard, with a volume of its own so that one can fade under another. */
  private readonly players = new Map<PieceName, { player: Player; hands: [Synth, Synth]; gain: GainNode }>()
  private readonly beat = new Clock()
  /** Up to when the music has been written down; and whether it is night. */
  private written = 0
  /** The time by the sound's own clock, which goes forward in lumps, made even; and when that was last seen to. */
  private even = 0
  private seen = 0
  private dark = false
  private readonly seams = new Seams()
  private readonly arpeggio = new Arpeggio()
  private clock = 0
  private readonly timer: number
  private readonly untimed: () => void
  private readonly stop = new AbortController()
  private readonly last = new Map<string, number>()
  private playing = true
  /** Whoever has sat down with the player, until the duel begins or comes to nothing: in which key, and how strong. */
  private showdown: { land: TrackName; grade: Grade; who: Opponent } | null = null
  /** Whether the player sits over something that wants thought. */
  private sitting = false
  private speech: Speech | null = null
  private met: Encounter | null = null
  private version = -1
  /** How loud and how clear the music is where the player is, and whether they sit at a duel, where there is none. */
  private where: [number, number] = [1, 16000]
  private atTable = false
  /** The land about the player, whatever is played there. */
  private land: TrackName = 'glade'
  private hushed = false
  /** What is laid over the tune as the player hops to it, and whether it is. */
  private readonly hard: Hard
  private readonly hardness: GainNode
  private roused = false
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
    this.gate = gain(this.music)
    this.wall.connect(this.gate)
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
    this.hardness = gain(this.far)
    this.hardness.gain.value = 0
    this.hard = new Hard(this.tune, this.hardness)
    // A browser lets nothing be heard until the player has touched the page.
    const wake = () => { if (!document.hidden && ctx.state === 'suspended') void ctx.resume() }
    const { signal } = this.stop
    for (const e of ['pointerdown', 'keydown']) addEventListener(e, wake, { signal, capture: true })
    document.addEventListener('visibilitychange', () => { if (document.hidden) void ctx.suspend(); else wake() }, { signal })
    wake()
    this.timer = window.setInterval(() => this.keepPlaying(), 60)
    this.untimed = keepTime(() => this.pulse)
  }

  /** How loud each is, from 0 to 1. The ear hears by ratios, so the middle of the slider is well under half. */
  apply({ music, sounds }: { music: number; sounds: number }) {
    const t = this.ctx.currentTime
    this.music.gain.setTargetAtTime(music ** 2 * 1.5, t, 0.03)
    this.effects.gain.setTargetAtTime(sounds ** 2 * 1.5, t, 0.03)
    this.playing = music > 0
  }

  /** Writes the music down for so many seconds ahead. */
  private keepPlaying(ahead = 0.25) {
    if (this.ctx.state !== 'running') return
    // Nothing is played to a table that wouldn't hear it.
    if (this.atTable) { for (const p of this.players.values()) p.player.rest(); return }
    for (const [name, p] of this.players) if (!this.playing || !this.seams.levels.has(name)) p.player.rest()
    const until = Math.max(this.written, this.ctx.currentTime + ahead)
    // The clock leans to whatever is loudest, a little at a time; what has been written down already stays as it is.
    let tempo = 0, sum = 0
    for (const [name, level] of this.seams.levels) { tempo += this.voice(name).player.version.tempo * level; sum += level }
    if (sum > 0) this.beat.turn(Math.max(this.written, this.ctx.currentTime), this.written ? this.beat.tempo + (tempo / sum - this.beat.tempo) * GLIDE : tempo / sum)
    this.written = until
    if (this.playing) for (const name of this.seams.levels.keys()) { const { player, hands } = this.voice(name); player.upTo(hands, this.beat, until, this.dark) }
    const { lead } = this.seams
    if (this.roused && lead) { const { player } = this.voice(lead), { swing: late, meter } = pieceOf(lead); this.hard.upTo(this.beat, until, { began: player.began, late, meter, chord: beat => player.chordAt(beat) }) }
  }

  /** The player hops in time to the tune, or has left off: for so long it has a harder drum and a harder bass over it. To be called at every moment. */
  rouse(on: boolean) {
    const now = on && this.playing && this.ctx.state === 'running' && !this.sitting && !this.showdown && !this.atTable && !this.hushed && !!this.seams.lead
    if (now === this.roused) return
    this.roused = now
    if (now) this.hard.begin(this.beat); else this.hard.rest()
    this.hardness.gain.setTargetAtTime(now ? this.seams.lead! in QUIET ? HUSHED : 1 : 0, this.ctx.currentTime, now ? 0.004 : 0.14)
    if (now) this.keepPlaying()
  }

  private smooth() {
    const now = performance.now() / 1000, t = this.ctx.currentTime
    this.even += now - this.seen
    this.seen = now
    const off = t - this.even
    this.even = Math.abs(off) > 0.12 ? t : this.even + off * 0.04
  }

  /** Where the music has got to, for whoever would keep step with it. With the music off there is nothing to keep step with, and everyone walks as they please. */
  get pulse(): Pulse | null {
    if (this.ctx.state !== 'running' || !this.written || !this.playing) return null
    this.smooth()
    const { lead } = this.seams
    if (!lead) return null
    const { player } = this.voice(lead), { swing: late, meter } = pieceOf(lead), { beat, even } = this, { began } = player
    return {
      at: halves(beat.beatAt(even) - began, late), until: half => beat.when(began + swing(half / 2, late)) - even,
      rate: beat.tempo / 30, meter, dark: player.dark, walk: WALKS[lead as TrackName] ?? null,
      late: Math.min(0.25, (this.ctx.outputLatency || 0) + ANSWER),
    }
  }

  private voice(name: PieceName) {
    let p = this.players.get(name)
    if (!p) {
      const gain = this.ctx.createGain()
      gain.gain.value = 0
      gain.connect(this.tune.out)
      const track = pieceOf(name), hand = (vol: number) => { const g = this.ctx.createGain(); g.gain.value = vol; g.connect(gain); return this.tune.at(g) }
      this.players.set(name, (p = { player: new Player(track), hands: [hand(track.vol), hand(track.night.vol)], gain }))
    }
    return p
  }

  /** What there is to hear where the player is, if it isn't the land's. */
  private own(sim: Sim): PieceName | undefined {
    if (this.showdown) return `showdown/${this.showdown.land}/${this.showdown.grade}`
    if (this.sitting) return 'lamplight'
    // In the wild at night no land has a tune, but by the lamps of the night market it has.
    if (this.dark && sim.area === sim.world && !sim.system<Market>('market').lights(sim.player.x, sim.player.y)) return 'wilds'
    return ({ world: undefined, town: TOWN, room: 'lamplight', dungeon: 'below' } as const)[sim.area.kind]
  }

  /** Fades each piece up or down by where the player is, and has a new one come in at once where it should. */
  private mix(sim: Sim) {
    const t = this.ctx.currentTime, dt = Math.min(0.5, t - this.clock), { seams } = this, was = seams.piece
    this.clock = t
    if (dt <= 0) return
    seams.step(dt, landsAround(sim.area, sim.player.x, sim.player.y), this.own(sim))
    for (const [name, level] of seams.levels) this.voice(name).gain.gain.setTargetAtTime(loudness(level), t, seams.cut ? CUT.rise : 0.05)
    for (const [name, p] of this.players) if (!seams.levels.has(name)) p.gain.gain.setTargetAtTime(0, t, seams.cut ? CUT.fall : 0.05)
    if (seams.piece !== was && seams.cut) this.strike(seams.piece!)
    seams.follow(this.beat.beatAt(t))
  }

  /** Has a piece begin now, on a beat of its own: whoever goes in at a door doesn't wait for the last one's. */
  private strike(name: PieceName) {
    if (this.ctx.state !== 'running') return
    const { player } = this.voice(name), { tempo } = this.dark ? pieceOf(name).night : pieceOf(name), first = this.ctx.currentTime + CUT.first, { showdown } = this
    const beat = this.beat.strike(first, tempo)
    this.written = first
    player.rest()
    player.startAt(beat + (showdown ? STING : 0), this.dark)
    const kind = showdown && kindOf(showdown.who.deck, showdown.who.look, showdown.who.name)
    if (kind) sting(this.from(EVEN[kind], 0, CUT.first), this.from(1, 0, CUT.first), kind, homeOf(showdown.land), showdown.grade, 60 / tempo)
    this.keepPlaying()
  }

  /** What is being played, or was to be: for whoever looks into it. */
  get piece(): PieceName | null { return this.atTable ? null : this.seams.piece }

  /** Somebody and the player have been made to sit down together. */
  face(who: Opponent, sim: Sim) {
    const { kind } = sim.area, lands = landsAround(sim.area, sim.player.x, sim.player.y)
    const land = kind === 'town' || kind === 'room' ? TOWN : LANDS[lands.indexOf(Math.max(...lands))]
    this.showdown = { who, land, grade: holds(who) ? 6 : (Math.max(1, Math.min(5, Math.round(who.strength))) as Grade) }
    this.settle()
  }

  /** They have parted again, or never sat down after all. */
  part() { this.showdown = null; this.settle() }

  /** The player sits down to something that wants thought, a deck or a book, or gets up from it. */
  sit(on: boolean) { this.sitting = on; this.settle() }

  /** The player is about to be somewhere else. It takes a moment to draw the place, in which nobody can see to the music, so that is seen to first. */
  arrive(sim: Sim) {
    if (this.version === sim.version) return
    this.enter(sim)
    this.mix(sim)
    this.keepPlaying(2.5)
  }

  private play(name: Effect | (string & {}), vol = 1, pan = 0, later = 0, how: (s: Synth) => void = EFFECTS[name as Effect]) {
    if (this.ctx.state !== 'running' || vol < 0.03) return
    // The same thing twice at once is only louder.
    const now = this.ctx.currentTime
    if (now - (this.last.get(name) ?? -1) < 0.05) return
    this.last.set(name, now)
    how(this.from(vol, pan, later))
  }

  private from(vol: number, pan: number, later = 0): Synth {
    const g = this.ctx.createGain(), p = this.ctx.createStereoPanner()
    g.gain.value = vol
    p.pan.value = Math.max(-0.8, Math.min(0.8, pan))
    g.connect(p)
    p.connect(this.effects)
    p.connect(this.echo)
    // Nothing lasts longer than this, and what is left standing would pile up.
    setTimeout(() => { g.disconnect(); p.disconnect() }, 4000)
    return this.synth.at(g, later)
  }

  /** What a blow of the player's sounds, in the manner of the land and over whatever the music is on by then. */
  private blow(later: number): (s: Synth) => void {
    const t = this.ctx.currentTime + later + 0.01, { chord } = this.under(t)
    const [f, ...over] = this.arpeggio.next(chord ?? 'C', t).map(n => 440 * 2 ** ((n - 69) / 12))
    return s => slash(s, this.land, f, over)
  }

  /** pulse is what the player's jumps are to keep to, if anything. */
  react(happenings: readonly Happening[], sim: Sim, pulse: Pulse | null) {
    const me = sim.player
    for (const h of happenings) {
      const dx = h.x - me.x, d = Math.hypot(dx, h.y - me.y), near = h.kind === 'ambush' ? 1 : CARRIES.has(h.kind) ? Math.max(0.12, 1 - d / 34) : Math.max(0, 1 - d / 13), pan = dx / 9
      if (h.kind === 'splash') this.play(h.force > 4 ? 'splash' : 'slop', near, pan)
      const name = h.kind in HEARD ? HEARD[h.kind] : h.kind
      // The player's own hop, blow and landing wait for the beat, if they come just before it.
      const mine = h.actor === me, later = mine && (h.kind === 'jump' || h.kind === 'swing' || h.kind === 'land') ? nudge(pulse, h.kind === 'land' ? 0.03 : 0.06) : 0
      if (mine && h.kind === 'swing') { this.play('swing', 1, 0, later, this.blow(later)); continue }
      if (mine && h.kind === 'jump') { this.play('jump', 1, 0, later, s => hop(s, h.force)); continue }
      if (mine && h.kind === 'land' && this.roused) this.hard.stomp(this.ctx.currentTime + later)
      if (name && name in EFFECTS) this.play(name as Effect, near, pan, later)
      else if (name && name in NOISES) this.play(name, near, pan, later, s => NOISES[name](s, h))
    }
  }

  frame(sim: Sim, feet: Feet, dark: boolean) {
    this.dark = dark
    const around = landsAround(sim.area, sim.player.x, sim.player.y)
    this.land = LANDS[around.indexOf(Math.max(...around))]
    if (this.version !== sim.version) this.enter(sim)
    this.mix(sim)
    const den = sim.area.den, t = this.ctx.currentTime
    if (den && !this.showdown && !this.sitting) {
      // Her snoring is what one has to listen to, so the music leaves off at her door.
      const near = Math.max(0, Math.min(1, (sim.player.y - den.threshold + 1) / 5))
      this.far.gain.setTargetAtTime(den.dragon.tame ? 0.4 : 0.05 + near * 0.45, t, 0.4)
    }
    const hush = !this.showdown && !this.sitting && sim.systems.some(s => s.hush?.(sim))
    if (hush !== this.hushed) { this.hushed = hush; if (hush) this.far.gain.setTargetAtTime(0.06, t, 0.4); else this.settle() }
    if (sim.encounter !== this.met) {
      this.met = sim.encounter
      // Whoever sits down with the player has a flourish instead (stings.ts).
      if (this.met && !this.showdown) this.play(this.met.how === 'loot' ? 'loot' : this.met.how === 'challenge' ? 'duel' : 'caught')
    }
    if (sim.speech !== this.speech) {
      this.speech = sim.speech
      const s = this.speech
      if (s && isActor(s.of)) mumble(this.from(0.8, (s.of.x - sim.player.x) / 9), s.text, 210 + (((s.of.variant % 100000) * 73 + s.of.id * 31) % 260))
      else if (s && 'piece' in s.of && s.of.piece === 'dragon' && den?.dragon.tame && s.text.startsWith('Mm')) mumble(this.from(1.4, 0), s.text, 105)
      else if (s && !isActor(s.of) && s.of.piece !== 'chest' && s.of.piece !== 'cat' && !(s.of.piece === 'dragon')) this.play('read')
    }
    if (this.ctx.state !== 'running') return
    const lag = this.seen > performance.now() / 1000 - 0.1 ? this.even - this.ctx.currentTime : 0
    if (feet.flourish !== null) FLOURISHES[feet.gait]?.(this.from(0.8, 0, Math.max(0, feet.flourish + lag)))
    if (feet.heard) {
      const { wait, force, left, gait } = feet.heard, later = Math.max(0, wait + lag)
      if (gait === 'wade') EFFECTS[left ? 'blorp' : 'shlup'](this.from(0.8, 0, later))
      else {
        // The ground is heard first, and the manner of walking only colors it.
        const tread = TREADS[gait], vol = [0.36, 0.55, 0.85][force]
        EFFECTS[this.step(sim)](this.from(tread ? vol * 0.75 : vol, 0, later))
        tread?.(this.from(vol, 0, later), force === 2, left)
      }
    }
  }

  private step(sim: Sim): Effect {
    if (sim.area.kind === 'dungeon') return 'stone'
    if (sim.area.kind === 'room') return 'boards'
    const g = sim.area.ground[tileAt(sim.area, sim.player.x, sim.player.y)]
    return g === Ground.Bridge ? 'boards' : g === Ground.Road ? 'road' : 'grass'
  }

  private settle() {
    const t = this.ctx.currentTime, [loud, clear] = this.showdown || this.sitting ? [1, 16000] : this.where
    this.far.gain.setTargetAtTime(loud, t, 0.06)
    this.wall.frequency.setTargetAtTime(clear, t, 0.06)
  }

  /** The player sits down to a duel, which has no music, so the showdown ends on its last chord; or gets up from one, and the music comes back. */
  table(on: boolean) {
    if (this.atTable === on) return
    this.atTable = on
    if (on && this.showdown && this.playing && this.ctx.state === 'running') cadence(this.tune.at(this.music, 0.06), homeOf(this.showdown.land), this.showdown.grade)
    if (on) this.part()
    this.gate.gain.setTargetAtTime(on ? 0 : 1, this.ctx.currentTime, on ? 0.06 : 0.6)
  }

  /** The land whose music is the loudest, and the chord it is on at that time. */
  private under(t: number): { land: PieceName; chord: string | null } {
    let land: PieceName = 'glade', most = 0
    for (const [name, level] of this.seams.levels) if (level > most) { most = level; land = name }
    return { land, chord: this.playing && most ? this.voice(land).player.chordAt(this.beat.beatAt(t)) : null }
  }
  /** A card has come: notes going up through the chord the music is on, the more of them the more the card is. */
  chime(much: number) {
    this.play('chime', 1, 0, 0, s => {
      const tones = tonesOf(this.under(this.ctx.currentTime + 0.05).chord ?? 'C'), up = tones.length > 4 ? 0 : 12
      for (let i = 0; i < 4 + much; i++) { const n = (tones[i] ?? tones[i % tones.length] + 12) + up, f = 440 * 2 ** ((n - 69) / 12); s.tone({ type: 'triangle', from: f, long: 0.18 + (i === 3 + much ? 0.3 : 0), vol: 0.12, at: i * 0.075 }) }
    })
  }

  /** Something heard of the page and not of the world: a pack torn open, a card turned over. */
  noise(name: string, force: number) { if (name in NOISES) this.play(name, 1, 0, 0, s => NOISES[name](s, { kind: name, x: 0, y: 0, force } as Happening)) }

  /** How the duel went. */
  outcome(won: boolean) { this.play(won ? 'loot' : 'trip') }

  private enter(sim: Sim) {
    const { kind } = sim.area, t = this.ctx.currentTime
    const [loud, clear, echo] = { world: [1, 16000, 0], town: [1, 16000, 0], room: [1, 16000, 0.05], dungeon: [1, 16000, 0.4] }[kind]
    this.where = [loud, clear]
    this.settle()
    this.echo.gain.setTargetAtTime(echo, t, 0.1)
    if (this.was) this.play(kind === 'dungeon' ? 'descend' : kind === 'room' || this.was === 'room' ? 'door' : 'arrive')
    this.was = kind
    this.version = sim.version
  }

  dispose() {
    clearInterval(this.timer)
    this.stop.abort()
    this.untimed()
    void this.ctx.close()
  }
}
