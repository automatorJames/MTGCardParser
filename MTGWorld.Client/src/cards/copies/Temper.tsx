import { TEMPERS, type TemperName } from '../../art/tempers.ts'
import { things, urlOf } from './Worn.tsx'

/** What the one who plays that deck is like at the table, if they have a temper. */
export function temperOf(deck: string | null | undefined): TemperName | null {
  if (!deck) return null
  const { salty, sharp } = things()
  return salty.includes(deck) ? 'salty' : sharp.includes(deck) ? 'sharp' : null
}

/** The sign of a creature's temper, the word for it, and what that means for whoever plays it. */
export function Temper({ of, said }: { of: string | null | undefined; said: string }) {
  const name = temperOf(of)
  if (!name) return null
  const { icon, word, say } = TEMPERS[name]
  return <p className={`temper ${name}`}><img src={urlOf(name, () => icon)} alt="" /><span><b>{word}.</b> {say(said[0].toUpperCase() + said.slice(1))}</span></p>
}
