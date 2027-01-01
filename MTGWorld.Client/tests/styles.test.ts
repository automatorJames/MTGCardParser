import assert from 'node:assert/strict'
import { readdirSync, readFileSync } from 'node:fs'
import { test } from 'node:test'

// Every stylesheet is on every page once it has been loaded, so a short name at the root of a selector reaches into all the
// other screens. A sheet that isn't shared therefore begins each selector with a root of its own.

const SRC = new URL('../src/', import.meta.url)
/** The sheets that are for everybody, on purpose. What is really used in common goes in one of these. */
const SHARED = new Set(['index.css', 'cards/cards.css', 'cards/copies.css', 'cards/copies/worn.css', 'cup/law.css'])
/** The outermost classes of each other sheet's screens. A new sheet needs its line here. */
const ROOTS: Record<string, string[]> = {
  'cards/arrival.css': ['arrival'],
  'ui/aids/coin.css': ['coin-gift'],
  'ui/small/two-lands.css': ['two-lands'],
  'cards/ending.css': ['settled'],
  'cards/owned.css': ['owned'],
  'cards/cheer.css': ['confetti', 'fuller', 'brand-new'],
  'ui/widgets/collecting.css': ['collecting'],
  'foe/across.css': ['at-table', 'across', 'posing', 'rematch'],
  'ui/aids/aids.css': ['reporting', 'dev-tools', 'dev-skip'],
  'ui/book/book.css': ['tome'],
  'ui/bounties/bounties.css': ['bounties', 'pick-one', 'tracker', 'wages', 'pick-three', 'pick-take'],
  'ui/cup/cup.css': ['tourney', 'precons', 'rule-change', 'cup-keepsakes', 'cup-names'],
  'ui/deep/deep.css': ['deep-door', 'deep-life'],
  'ui/draft/draft.css': ['draft'],
  'ui/first/first.css': ['swap', 'family'],
  'ui/gear/gear.css': ['outfitter', 'equipment', 'new-gear', 'gear-worn'],
  'ui/guardian/guardian.css': ['guardian', 'herald'],
  'ui/judge/judge.css': ['judge'],
  'ui/map/map.css': ['chart'],
  'ui/market/market.css': ['late-market'],
  'ui/menu/menu.css': ['menu'],
  'ui/room/room.css': ['room', 'draft-room'],
  'ui/ownshop/ownshop.css': ['own-shop', 'own-sign', 'own-trouble'],
  'ui/packs/packs.css': ['packs', 'opening'],
  'ui/screens/letter.css': ['town-letter', 'night-screen'],
  'ui/screens/night.css': ['night-screen', 'hearts', 'evening'],
  'ui/shop/shop.css': ['store', 'nighttime'],
  'ui/shop/yours.css': ['your-cards', 'counter-helps'],
  'ui/small/mulligan.css': ['news-sheet'],
  'ui/small/small.css': ['mirror', 'scarecrow', 'well', 'caught'],
  'ui/small/looks.css': ['looks'],
  'ui/swag/swag.css': ['swag', 'bench', 'swag-stall', 'swag-pic', 'swag-won', 'grudge', 'temper', 'till-says'],
  'ui/widgets/tidings.css': ['veil', 'tidings', 'links'],
  'ui/wild/wild.css': ['torn-maps', 'dare', 'cats', 'stake-note', 'wild-dare'],
}

const sheets = readdirSync(SRC, { recursive: true, encoding: 'utf8' }).filter(f => f.endsWith('.css')).map(f => f.replaceAll('\\', '/')).sort()

interface Sheet { selectors: string[]; frames: string[]; plays: string[] }
/** The selectors of a sheet one by one, those within another with the outer one before them; its keyframes, and the names of the animations it plays. */
function read(css: string): Sheet {
  const s: Sheet = { selectors: [], frames: [], plays: [] }, open: (string[] | null)[] = []
  let said = ''
  const play = () => { for (const m of said.matchAll(/(?:^|[;\s])animation(?:-name)?\s*:([^;]*)/g)) for (const one of apart(m[1].replace(/\([^()]*\)/g, ''))) { const name = one.trim().split(/\s+/).find(w => /^[a-z][\w-]*$/.test(w) && !WORDS.has(w)); if (name) s.plays.push(name) } }
  for (const c of css.replace(/\/\*[\s\S]*?\*\//g, '').replace(/"(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'/g, '""')) {
    if (c === '{') {
      const head = said.trim(), within = open.at(-1)
      if (head.startsWith('@keyframes')) { s.frames.push(head.slice(10).trim()); open.push(null) } else if (within === null) open.push(null)
      else if (head.startsWith('@')) open.push(within ?? [])
      else { const all = (within?.length ? within : ['']).flatMap(o => apart(head).map(x => `${o} ${x.trim()}`.replace(' &', '').trim())); s.selectors.push(...all); open.push(all) }
      said = ''
    } else if (c === '}' || c === ';') { play(); said = ''; if (c === '}') open.pop() } else said += c
  }
  return s
}
const WORDS = new Set(['none', 'both', 'forwards', 'backwards', 'infinite', 'alternate', 'reverse', 'normal', 'linear', 'ease', 'ease-in', 'ease-out', 'ease-in-out', 'running', 'paused'])
/** What stands between the commas that aren't within brackets. */
function apart(list: string): string[] {
  const all = ['']
  let deep = 0
  for (const c of list) { if (c === '(') deep++; else if (c === ')') deep--; if (c === ',' && !deep) all.push(''); else all[all.length - 1] += c }
  return all
}
const classes = (part: string) => [...part.matchAll(/\.([a-zA-Z][\w-]*)/g)].map(m => m[1])
/** The parts of a selector between its spaces, >, + and ~. */
const parts = (selector: string) => { const all = ['']; let deep = 0; for (const c of selector) { if (c === '(') deep++; else if (c === ')') deep--; if (!deep && /[\s>+~]/.test(c)) { if (all.at(-1)) all.push('') } else all[all.length - 1] += c } return all }

const text = (f: string) => readFileSync(new URL(f, SRC), 'utf8'), known = new Map(sheets.map(f => [f, read(text(f))]))
const common = new Set([...SHARED].flatMap(f => known.get(f)!.selectors.flatMap(classes)))

test('every stylesheet is shared or says what the roots of its screens are', () => {
  assert.deepEqual(sheets.filter(f => !SHARED.has(f)), Object.keys(ROOTS).sort())
})

test('no stylesheet reaches out of its own screens', () => {
  const out: string[] = []
  for (const [f, roots] of Object.entries(ROOTS)) for (const selector of known.get(f)!.selectors) {
    // Nothing may stand before its own root but classes that everybody knows.
    const all = parts(selector).map(classes), at = all.findIndex(p => p.some(c => roots.includes(c)))
    if (at < 0 || all.slice(0, at).some(p => !p.length || p.some(c => !common.has(c)))) out.push(`${f}: ${selector}`)
  }
  assert.deepEqual(out, [], 'these begin with no root of their own')
})

test('a root is in no other stylesheet', () => {
  const out: string[] = []
  for (const [f, roots] of Object.entries(ROOTS)) for (const [g, { selectors }] of known) if (g !== f) for (const r of roots) if (!common.has(r) && selectors.some(s => classes(s).includes(r))) out.push(`${r} of ${f} is in ${g} too`)
  assert.deepEqual(out, [])
})

test('keyframes have names of their own, and what plays is there', () => {
  const by = new Map<string, string>(), out: string[] = []
  for (const [f, { frames }] of known) for (const k of frames) { if (by.has(k)) out.push(`${k} is in ${by.get(k)} and in ${f}`); by.set(k, f) }
  // One of another screen's may not have been loaded yet.
  for (const [f, { plays }] of known) for (const k of plays) if (by.get(k) !== f && !SHARED.has(by.get(k) ?? '')) out.push(`${f} plays ${k}, which is ${by.has(k) ? `in ${by.get(k)}` : 'nowhere'}`)
  assert.deepEqual(out, [])
})
