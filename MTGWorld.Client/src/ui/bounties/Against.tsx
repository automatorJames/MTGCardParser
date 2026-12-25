import { type Duel, usePlayer } from '../../cards/world.ts'
import { guardianOf } from '../../world/guardians/index.ts'
import { YOUNG } from '../../world/first/cast.ts'
import { bountiesOf, many, payOf } from './api.ts'
import { ROSTER } from '../../world/mobs.ts'
import './bounties.css'

/** What each begins with, as the server says. */
interface Sides { you?: { life: number } | null; them?: { life: number } | null }

/** Whether there are any number of them about, or only the one: guardians, and whoever sits at the end of a dungeon, aren't in the roster. */
const isKind = (name: string) => ROSTER.some(k => k.name === name)
/** A creature is an "it"; people, guardians among them, are a "they". */
export const isIt = (kind: string) => isKind(kind) || YOUNG.some(y => y.name === kind)
const times = (n: number) => (n === 1 ? 'once' : n === 2 ? 'twice' : `${n < 11 ? many(n) : n} times`)

const Rosette = () => <svg viewBox="0 0 11 14" width="22" height="28" shapeRendering="crispEdges" aria-hidden="true"><path fill="#1c4296" d="M2 8h3v6H4v-1H3v1H2zM6 8h3v6H8v-1H7v1H6z" /><path fill="#2f6fe0" d="M3 1h5v1h1v1h1v5H9v1H8v1H3V9H2V8H1V3h1V2h1z" /><path fill="#fff" d="M4 3h3v1h1v3H7v1H4V7H3V4h1z" /><path fill="#e5b83f" d="M5 5h1v1H5z" /></svg>

/** Whom one is up against: how strong, by five pips, with how much life each begins, and how it went the times before. */
export function Against({ duel, foe }: { duel: Duel & Sides; foe: { strength: number; life: number; deck?: string } }) {
  const player = usePlayer(), id = foe.deck?.startsWith('bounty/') ? Number(foe.deck.slice(7)) : null, b = bountiesOf(player)?.held.find(h => h.id === id)?.bounty, hunt = b?.kind === 'hunt' ? b : null
  const kind = hunt?.creature ?? foe.deck ?? '', [won, lost, drawn] = payOf(player)?.fared[kind] ?? [0, 0, 0], strength = hunt?.strength ?? foe.strength
  const it = !hunt && isIt(kind), one = isKind(kind)
  return (
    <>
      {hunt ? <p className="titled">{hunt.title} <small>({hunt.creature})</small></p> : null}
      <p className="pips" role="img" aria-label={`Strength ${strength} of 5`}>{[1, 2, 3, 4, 5].map(n => <i key={n} className={n <= strength ? `on s${strength}` : undefined} />)}</p>
      {hunt ? <p className="greet">{hunt.greet}</p> : null}
      <p>{duel.you && duel.them ? `You have ${duel.you.life} life, and ${it ? 'it has' : 'they have'} ${duel.them.life}. ${it ? 'It plays' : 'They play'}` : `${foe.life} life, and plays`} “{duel.deckName}.”</p>
      {duel.learned ? <p className="learned"><Rosette /> {it ? 'It has' : 'They have'} learned from later sets than {it ? 'its' : 'their'} own.</p> : null}
      <p className="record">{won + lost + drawn === 0 ? `You have never played ${one ? 'one of these' : it ? 'it' : 'them'}.` : [won && `won ${times(won)}`, lost && `lost ${times(lost)}`, drawn && `drawn ${times(drawn)}`].filter(Boolean).join(', ').replace(/^/, 'You have ').replace(/, ([^,]*)$/, ' and $1') + ` against ${isKind(kind) ? `the ${kind}` : duel.foe}.`}{won === 0 && kind ? guardianOf(kind) ? ' Win, and the next set comes out, and you may choose one of three cards.' : ` Win, and you may keep one of three of ${it ? 'its' : 'their'} cards as well.` : ''}</p>
    </>
  )
}
