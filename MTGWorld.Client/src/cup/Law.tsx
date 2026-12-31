import { memo } from 'react'
import { useFormat } from './format.ts'
import { type Blame, legalWords, stands, WORDS } from './legal.ts'
import './law.css'

// The same signs wherever a card or a deck may or may not be played in a tournament: a cup for one that may, a cup with a line through it for one that
// may not, and a 1 for a card of which there may be only one. They differ in shape, and say what they mean to whoever points at them.

const CUP = ['..#######..', '###.....###', '#.#.....#.#', '#.#.....#.#', '###.....###', '..#.....#..', '...#...#...', '....###....', '.....#.....', '...#####...', '...........']
const draw = (rows: string[]) => rows.map((row, y) => [...row].map((c, x) => (c === '#' ? `M${x} ${y}h1v1h-1z` : '')).join('')).join('')
const FULL = draw(CUP.map((row, y) => (y > 0 && y < 7 ? row.replace(/^(.*?#+\.*#|#+|\.+#)(\.+)(#.*)$/, (_, a: string, b: string, c: string) => a + '#'.repeat(b.length) + c) : row)))
const LINED = draw(CUP), SLASH = draw(CUP.map((_, y) => [...'...........'].map((_, x) => (x === 10 - y || x === 9 - y ? '#' : '.')).join('')))

/** A cup, or one with a line through it. */
export function CupMark({ not }: { not?: boolean }) {
  return <svg className={`cup-mark${not ? ' not' : ''}`} viewBox="0 0 11 11" shapeRendering="crispEdges" aria-hidden="true"><path d={not ? LINED : FULL} />{not ? <path className="slash" d={SLASH} /> : null}</svg>
}

/** On a card, in the corner of its picture across from its condition: only if it may not be played in tournaments, or only one of it. */
export const Law = memo(function Law({ name }: { name: string }) {
  const f = useFormat(), why = f && stands(f, name).why
  if (!why) return null
  const one = why === 'restricted' || why === 'legend'
  return <span className={`law${one ? ' one' : ''}`} role="img" aria-label={WORDS[why]} title={WORDS[why]}>{one ? '1' : <CupMark not />}</span>
})

/** The same in words, for where there is room for them. */
export function LawWords({ name }: { name: string }) {
  const f = useFormat()
  return f ? <span className="law-words"><CupMark not={!stands(f, name).most} /> {legalWords(f, name)}</span> : null
}

/** What is wrong with a card in a deck, beside its name. */
export const Blamed = ({ of }: { of: Blame }) => <span className="law-line" role="img" aria-label={WORDS[of]} title={WORDS[of]}>{of === 'restricted' || of === 'legend' ? <b>1</b> : of === 'many' ? <b>4</b> : of === 'lacks' ? <b>?</b> : <CupMark not />}</span>
