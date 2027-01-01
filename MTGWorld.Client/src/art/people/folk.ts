import { type Identity, type Race, whoIs } from '../../world/crowd.ts'
import { pick, rng } from '../../world/rng.ts'
import { hex, mix, type RGB } from '../pixels.ts'
import type { Build, Locks } from './build.ts'

// What somebody looks like by nature, from who they are (world/crowd.ts): skin, hair and how it is worn, beard, build and face. Their clothes are laid over it.

/** From the fairest to the darkest; each race's tones go on into the next one's. */
const SKIN: Record<Race, readonly string[]> = {
  white: ['#f8dcc4', '#f4d0b0', '#f1cba6', '#ecc19c', '#e8b98f', '#deac82'],
  asian: ['#f4d6b0', '#eecb9f', '#e5bd8c', '#d9aa78', '#cb9a68'],
  hispanic: ['#e2b48c', '#d5a076', '#c89064', '#b97f54', '#a87048'],
  black: ['#a06c48', '#8c5a3a', '#7d4e33', '#70452d', '#643c28'],
}
const HAIR: Record<Race, readonly string[]> = {
  white: ['#2e211a', '#4a2f1c', '#5c3d26', '#6a4630', '#7d5434', '#8f6a42', '#b58a4e', '#d2b06a', '#9c4a22'],
  asian: ['#1b191f', '#211d20', '#2a2220', '#34271f'],
  hispanic: ['#1d1816', '#281c17', '#35231a', '#462d1e'],
  black: ['#171412', '#1e1815', '#261c17', '#30221a'],
}
const EYES: Record<Race, readonly string[]> = {
  white: ['#3f6fa8', '#5f7f8f', '#4a7a3a', '#5a3a22', '#7a5a2a', '#6a4a30'], asian: ['#3a2a20', '#2e2018', '#4a3222'], hispanic: ['#3a2a20', '#4a3222', '#5a3a22', '#7a5a2a'], black: ['#2e2018', '#3a2a20', '#4a3222'],
}
const GREY = ['#b9b5b6', '#d2cec9', '#e6e2dc', '#9c9899']
/** How hair is worn: a man's, and a woman's. */
const CUTS: Record<Race, readonly [readonly Locks[], readonly Locks[]]> = {
  white: [['short', 'short', 'short', 'swept', 'swept', 'long', 'tail', 'curly', 'fringe'], ['long', 'waves', 'tail', 'bun', 'plait', 'curly']],
  asian: [['short', 'short', 'swept', 'fringe', 'fringe', 'tail'], ['long', 'long', 'tail', 'bun', 'plait']],
  hispanic: [['short', 'short', 'swept', 'swept', 'curly', 'tail'], ['waves', 'long', 'tail', 'bun', 'plait']],
  black: [['crop', 'crop', 'crop', 'afro', 'locs', 'none'], ['afro', 'locs', 'crop', 'bun']],
}
const LIPS = ['#b0504a', '#a8445c', '#9c4a44']

export type Nature = Pick<Build, 'skin' | 'hair' | 'sex' | 'child' | 'old' | 'locks' | 'beard' | 'whiskers' | 'lips' | 'face'>
/** One of so many of a kind: the same for the same number. */
export function nature(who: Identity, seed: number): Nature {
  const r = rng(seed * 41 + 17), { race, sex, age } = who, man = sex === 'm', old = age === 'old', teen = age === 'teen', dark = race === 'black'
  const skin = hex(pick(r, SKIN[race])), own = hex(pick(r, HAIR[race])), grey = hex(pick(r, GREY)), turn = r(), bare = r(), chin = r()
  // Grey comes with the years: a little of it on some who are past thirty, and on everybody past fifty.
  const hair: RGB = old ? mix(own, grey, 0.75 + turn * 0.25) : age === 'middle' && turn < 0.3 ? mix(own, grey, 0.25 + turn) : own
  let locks = pick(r, CUTS[race][man ? 0 : 1])
  if (man && (old ? bare < 0.55 : age === 'middle' && bare < 0.2)) locks = bare < 0.12 ? 'none' : 'rim'
  else if (old && locks !== 'bun' && locks !== 'crop' && locks !== 'swept') locks = man ? (dark ? 'crop' : 'short') : 'bun'
  else if (teen && locks === 'none') locks = 'crop'
  const beard = man && !teen && chin < (old ? 0.5 : age === 'middle' ? 0.5 : 0.28)
  return {
    skin, hair, sex, child: teen, old, locks, beard, whiskers: beard ? (age === 'young' ? 0 : Math.floor(r() * 4)) : undefined, lips: !man && !teen && r() < 0.4 ? hex(pick(r, LIPS)) : undefined,
    face: { eyes: hex(pick(r, EYES[race])), brow: old ? 'bushy' : man ? pick(r, ['level', 'level', 'soft'] as const) : 'arch', mouth: teen || r() < 0.55 ? 'smile' : 'calm', jaw: man ? (teen ? 'round' : pick(r, ['round', 'round', 'square', 'gaunt'] as const)) : 'fine' },
  }
}
/** That of a villager, by their number. */
export const natureOf = (region: number, variant: number): Nature => nature(whoIs(variant), (variant % 1e5) * 9 + region)
