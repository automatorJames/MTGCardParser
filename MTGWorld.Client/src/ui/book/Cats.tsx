import { ROAD_CATS, COATS } from '../../world/wild/cats.ts'
import type { Cat } from '../../world/wild/told.ts'
import { wildOf } from '../../cards/wild.ts'
import type { Player } from '../../cards/world.ts'
import { Beast } from './Beast.tsx'
import { sized, usePocket } from './Cards.tsx'
import { Volume } from './Volume.tsx'
import '../wild/wild.css'

const PAGE = 12
/** What can be said of a cat by how often one has petted it. */
const HOW: [number, string][] = [[1, 'petted once'], [2, 'petted twice'], [5, 'knows you'], [10, 'puts up with you'], [20, 'tolerates you, warmly'], [Infinity, 'is yours. Rather, the other way about']]
const said = (n: number) => HOW.find(([most]) => n <= most)![1]
const POSES = ['sit', 'glad', 'walk', 'sleep']

/** Every cat the player has met, which is what books are for. */
export function Cats({ player, at, onAt }: { player: Player; at: number; onAt(n: number): void }) {
  const width = usePocket(), { cats, nextCat } = wildOf(player), pages = Math.max(1, Math.ceil(cats.length / PAGE / 2)) * 2, strokes = cats.reduce((n, c) => n + c.times, 0)
  const one = (c: Cat, i: number) => (
    <figure key={c.key} className="a-cat" style={{ rotate: `${((i * 7) % 5) - 2}deg` }}>
      <Beast look={`cat/${COATS[c.coat % COATS.length]}/${POSES[(i + c.times) % POSES.length]}`} room={[92, 64]} most={3} met view={i % 3 === 1 ? 'side' : 'front'} />
      <figcaption><b>{c.name}</b><small>{c.place}</small><i>{said(c.times)}</i></figcaption>
    </figure>
  )
  const page = (n: number) => {
    const here = cats.slice(n * PAGE, (n + 1) * PAGE)
    return (
      <div className="sheetlet records cats">
        <h2>{n === 0 ? 'Cats' : n === 1 && !here.length ? 'And others' : 'More cats'}</h2>
        {here.length ? <div className="litter">{here.map(one)}</div> : <p className="hand">{n === 0 ? 'None yet. They are in the towns, by the roads, and in the good chair. Any of them can be petted.' : 'Room for more. There is always room for more.'}</p>}
        {n === 0 && cats.length ? <p className="hand">{cats.length === 1 ? 'One cat' : `${cats.length} cats`}, petted {strokes === 1 ? 'once' : `${strokes} times`}. {nextCat > cats.length ? (nextCat - cats.length === 1 ? 'The next one you meet has something for you. They talk to each other.' : `${nextCat - cats.length} more, and one of them brings you something. They talk to each other.`) : 'Word has got round.'}</p> : null}
        {n === 1 && cats.length > ROAD_CATS ? <p className="hand">You smell of cat now. The cats approve.</p> : null}
      </div>
    )
  }
  return <><div className="tools"><span className="hand">Every cat you have petted is on this page. Nobody asked you to keep it.</span></div><div className="tome-body alone" style={sized(width)}><Volume pages={pages} at={at} onGo={onAt} page={page} /></div></>
}
