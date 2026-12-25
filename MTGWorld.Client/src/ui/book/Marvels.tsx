import { useMemo } from 'react'
import { PLUMES } from '../../art/marvels/small.ts'
import { picture } from '../../art/marvels/sheet.ts'
import { Pixels } from '../../art/pixels.ts'
import type { Game } from '../../game.ts'
import { BY_THE_WAY, FEATHERS, PASSERS } from '../../world/marvels/passing.ts'
import { SMASHABLE, type SmashKind } from '../../world/marvels/things.ts'
import { passersOn } from '../../world/systems/passers.ts'
import { smashOn } from '../../world/systems/smash.ts'
import { Sprite } from '../small/Sprite.tsx'
import { PORTRAIT } from '../widgets/passer.tsx'
import { sized, usePocket } from './Cards.tsx'
import { Volume } from './Volume.tsx'

/** The feather in one of the five colors. */
function plume(i: number): Pixels {
  const from = picture('feather'), p = new Pixels(from.w, from.h), c = PLUMES[i]
  for (let k = 0; k < from.data.length; k += 4) { for (let j = 0; j < 3; j++) p.data[k + j] = (from.data[k + j] * c[j]) / 255; p.data[k + 3] = from.data[k + 3] }
  return p
}

/** What was seen by the way, with the day of it; the feathers; and what has been broken, which somebody ought to keep count of. */
export function Marvels({ game, at, onAt }: { game: Game; at: number; onAt(n: number): void }) {
  const width = usePocket(), { seen, feathers } = passersOn(game.sim), { count } = smashOn(game.sim), plumes = useMemo(() => FEATHERS.map((_, i) => plume(i)), [])
  const met = PASSERS.filter(k => seen[k]).sort((a, b) => seen[a]!.day - seen[b]!.day), broken = (Object.entries(count) as [SmashKind, number][]).sort((a, b) => b[1] - a[1])
  const page = (n: number) => n === 0 ? (
    <div className="sheetlet records seen">
      <h2>Seen by the way</h2>
      {met.map(key => {
        const { title, line } = BY_THE_WAY[key], was = seen[key]!, [name, k] = PORTRAIT[key]
        return <figure key={key} className="passed"><span><Sprite of={picture(name)} k={k * 0.75} /></span><figcaption><b>{title}</b> <small>day {was.day}{was.times > 1 ? `, and ${was.times === 2 ? 'once' : `${was.times - 1} times`} since` : ''}</small><p className="hand">{line}</p></figcaption></figure>
      })}
      <p className="hand">{met.length === 0 ? 'Nothing out of the ordinary so far. One has to be out there when it goes by.' : met.length < PASSERS.length ? 'There is room on this page.' : 'That is everybody, as far as anybody knows.'}</p>
    </div>
  ) : (
    <div className="sheetlet records seen">
      <h2>Kept, and not kept</h2>
      <h3>Feathers</h3>
      {feathers.some(Boolean) ? <div className="plumes">{plumes.map((of, i) => <span key={i} className={feathers[i] ? undefined : 'none'}><Sprite of={of} k={6} label={`${FEATHERS[i]} feather`} /><small>{feathers[i] ? (feathers[i] > 1 ? `${FEATHERS[i]}, ${feathers[i]}` : FEATHERS[i]) : ''}</small></span>)}</div> : <p className="hand">None. Birds are careful with them.</p>}
      {feathers.every(Boolean) ? <p className="hand">All five. Held together, they pull a little, upwards.</p> : null}
      <h3>Broken</h3>
      {broken.length ? <><p>{broken.map(([k, n], i) => <span key={k}>{i ? ', ' : ''}{n} {n === 1 ? { crate: 'crate', barrel: 'barrel', pumpkin: 'pumpkin', pot: 'pot', puffball: 'puffball', chime: 'singing stone', snowman: 'snowman', egg: 'clockwork egg', hive: 'beehive' }[k] : SMASHABLE[k].many}</span>)}.</p><p className="hand">{count.snowman ? 'I’m sorry about the snowman.' : 'They were in the way. Most of them. Of something.'}</p></> : <p className="hand">Nothing at all. A clean conscience, and no idea what was in the pots.</p>}
    </div>
  )
  return <><div className="tools"><span className="hand">What there is no prize for having seen.</span></div><div className="tome-body alone" style={sized(width)}><Volume pages={2} at={at} onGo={onAt} page={page} /></div></>
}
