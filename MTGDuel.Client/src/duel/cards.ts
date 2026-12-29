import { type ReactNode, useSyncExternalStore } from 'react'
import { printingUrl } from '../decks/printings'
import type { CardEntry, CardFace, ObjectView } from './types'
import { tokenArtFor, tokenTextFor, type TokenIndex } from './tokens'

// The card catalog, fetched by name as cards come into view and kept for the page's life. A name the server
// doesn't know (a token, a card missing from the art sync) is remembered as null so it isn't asked for again.

const entries = new Map<string, CardEntry | null>()
const listeners = new Set<() => void>()
const wanted = new Set<string>()
let timer: number | undefined

/** How whoever puts a duel on screen has its cards pictured. */
export interface Pictures {
  /** Which picture to show for one of the assets' art (its path there, and the path to use). */
  art: (path: string) => string
  /** Whether a card looked at closely is shown as printed, or else in the frame it has everywhere. */
  scans: boolean
  /** What is laid over a card of the game (its wear, its sleeve), if anything. */
  over?: (object: ObjectView) => ReactNode
  /** What a side plays on and with, the viewer's own or the other's, if it isn't the plain table. */
  dress?: (mine: boolean) => Dress | undefined
}
/** Pictures (URLs) of a player's playmat, of the backs of their cards, and of what stands beside their library. */
export interface Dress { mat?: string; back?: string; box?: string; die?: string }
export const pictures: Pictures = { art: (path) => path, scans: true }

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

async function flush() {
  timer = undefined
  const names = [...wanted]
  wanted.clear()
  for (let i = 0; i < names.length; i += 60) {
    const batch = names.slice(i, i + 60)
    try {
      const query = batch.map((x) => `name=${encodeURIComponent(x)}`).join('&')
      const found: Record<string, CardEntry> = await (await fetch(`/api/cards?${query}`)).json()
      for (const name of batch) entries.set(name, found[name] ?? null)
    } catch {
      for (const name of batch) entries.delete(name)
    }
  }
  listeners.forEach((x) => x())
}

/** Asks for cards ahead of showing them (a decklist, a hand). */
export function prefetchCards(names: Iterable<string>) {
  for (const name of names) {
    if (!name || entries.has(name)) continue
    wanted.add(name)
  }
  if (wanted.size > 0 && timer === undefined) timer = window.setTimeout(flush, 20)
}

/** A card's catalog entry: undefined while it's being fetched, null when there is none. */
export function useCard(name: string | undefined | null): CardEntry | null | undefined {
  const entry = useSyncExternalStore(subscribe, () => (name ? entries.get(name) : null))
  if (name && entry === undefined) prefetchCards([name])
  return entry
}

/** The face a name refers to: the one with that name, else the front. */
export function faceOf(entry: CardEntry | null | undefined, name?: string | null, back?: boolean): CardFace | undefined {
  if (!entry) return undefined
  if (name) {
    const named = entry.faces.find((x) => x.name === name)
    if (named) return named
  }
  return back ? entry.faces[1] ?? entry.faces[0] : entry.faces[0]
}

/** Which image of a printing shows a face: its own when the faces have separate images, else the front's. */
function imageIndex(entry: CardEntry | null | undefined, face: CardFace | undefined) {
  const at = entry && face ? entry.faces.indexOf(face) : 0
  return at > 0 && face?.art ? at : 0
}

/**
 * A face's art: its own, or the card's front art when the faces share one image (split, adventure, flip cards); in
 * the printing a deck chose when given ("m10:146").
 */
export function artOf(entry: CardEntry | null | undefined, face: CardFace | undefined, printing?: string | null): string | undefined {
  if (printing && entry) return printingUrl(printing, 'art', imageIndex(entry, face))
  const art = face?.art ?? entry?.faces[0]?.art
  return art ? `/assets/${pictures.art(art)}` : undefined
}

export function scanOf(entry: CardEntry | null | undefined, face: CardFace | undefined, printing?: string | null): string | undefined {
  if (printing && entry) return printingUrl(printing, 'scan', imageIndex(entry, face))
  const scan = face?.scan ?? entry?.faces[0]?.scan
  return scan ? `/assets/${scan}` : undefined
}

// Token art, fetched once when the first token is drawn.
let tokenIndex: TokenIndex | null | undefined
const tokenListeners = new Set<() => void>()
const subscribeTokens = (listener: () => void) => {
  tokenListeners.add(listener)
  return () => { tokenListeners.delete(listener) }
}

function loadTokens() {
  if (tokenIndex !== undefined) return
  tokenIndex = null
  fetch('/assets/tokens.json').then((r) => (r.ok ? r.json() : {})).catch(() => ({})).then((x: TokenIndex) => {
    tokenIndex = x
    tokenListeners.forEach((l) => l())
  })
}

/** A token's art (a URL), from Scryfall's printings of tokens of its name; null while loading or when there's none. */
export function useTokenArt(token: Parameters<typeof tokenArtFor>[1] | null | undefined): string | null {
  const index = useTokens(!!token)
  const art = index && token ? tokenArtFor(index, token) : null
  return art ? `/assets/${pictures.art(art)}` : null
}

/** A token's rules text as printed on it; null while loading or when no printing is known. */
export function useTokenText(token: Parameters<typeof tokenTextFor>[1] | null | undefined): string | null {
  const index = useTokens(!!token)
  return index && token ? tokenTextFor(index, token) : null
}

function useTokens(wanted: boolean) {
  const index = useSyncExternalStore(subscribeTokens, () => tokenIndex)
  if (wanted && index === undefined) loadTokens()
  return index
}
