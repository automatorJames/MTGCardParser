import { TEMPERS, type TemperName } from '../../art/tempers.ts'
import { things, urlOf } from './Worn.tsx'

/** What the one who plays that deck is like at the table, if they have a temper. */
export function temperOf(deck: string | null | undefined): TemperName | null {
  if (!deck) return null
  const { salty, sharp } = things()
  return salty.includes(deck) ? 'salty' : sharp.includes(deck) ? 'sharp' : null
}

/** The sign of a creature's temper, with a word about it if there is room. */
export function Temper({ of, said }: { of: string | null | undefined; said?: boolean }) {
  const name = temperOf(of)
  if (!name) return null
  const { icon, word, say } = TEMPERS[name]
  return <p className={`temper ${name}`} title={`${word}. ${say}`}><img src={urlOf(name, () => icon)} alt="" />{said ? <span><b>{word}.</b> {say}</span> : word}</p>
}
