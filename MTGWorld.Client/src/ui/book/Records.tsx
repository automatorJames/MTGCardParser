import { type ReactNode, useMemo, useState } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { distance, type Entry, type Guide, type Share, summary } from '../../books/creatures.ts'
import { type Album, filled, slots } from '../../books/album.ts'
import { best as bestOf } from '../../cards/Copies.tsx'
import type { Mine } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { FREE, type Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { travelsOf } from '../../world/systems/travels.ts'
import { Beast } from './Beast.tsx'
import { Fill, sized, usePocket } from './Cards.tsx'
import { prizesHad } from './api.ts'
import { Volume } from './Volume.tsx'

const COLORS: [number, string][] = [[0, 'White'], [1, 'Blue'], [2, 'Black'], [3, 'Red'], [4, 'Green'], [8, 'Colorless']]
/** The ways a card comes to one, in a word or two, the more of them the higher up. */
const WAYS: Record<string, string> = { pack: 'Out of packs', bought: 'Bought', won: 'Won in duels', found: 'Found', swapped: 'Swapped for', gift: 'Presents', prize: 'Prizes', bounty: 'For bounties', loose: 'Loose, by the three', kept: 'Kept from drafts', cup: 'First prizes', drafted: 'Drafted', counter: 'Over my own counter', forged: 'Made by candlelight', pressed: 'Pressed flat', starter: 'There from the start' }
/** What one's feet have to say for themselves, by how many tiles they have gone. */
const FEET: [number, string][] = [[500, 'Barely out of the door.'], [1760 * 2, 'Your boots are nicely worn in.'], [1760 * 10, 'Your boots have asked for a raise.'], [1760 * 26, 'That’s a very long walk. You’ve earned a sandwich.'], [Infinity, 'A marathon, and nobody gave you a banana.']]

/** Everything that can be counted, on four pages: the cards first, as this is a book of them. */
export function Records({ guide, all, album, entries, player, game, onCreature }: { guide: Guide; all: Mine[]; album: Album; entries: Entry[]; player: Player; game: Game; onCreature(opening: number): void }) {
  const width = usePocket(), s = useMemo(() => summary(guide.duels), [guide]), { count: legs } = travelsOf(game.sim), most = (of: (e: Entry) => number) => entries.reduce<Entry | null>((a, e) => (of(e) > (a ? of(a) : 0) ? e : a), null), best = s.best && entries.find(e => e.creature.name === s.best!.creature)
  const times = (kind: string) => guide.counts.find(c => c.kind === kind)?.times ?? 0, came = guide.coins.reduce((n, c) => n + c.came, 0), went = guide.coins.reduce((n, c) => n + c.went, 0)
  const [at, setAt] = useState(0)
  const placed = (all: { place: number }[] = []) => { const places = all.map(d => d.place).filter(Boolean); return places.length ? `${all.length}, the best ${ordinal(Math.min(...places))}` : all.length }, decided = s.won + s.lost
  const rows = (all: [ReactNode, ReactNode][]) => <dl className="lines">{all.map(([a, b], i) => <div key={i}><dt>{a}</dt><dd>{b}</dd></div>)}</dl>
  const pages = (e: Entry) => Math.ceil(entries.length / 40) + e.no - 1, known = most(e => (e.met > 1 ? e.met : 0)), sore = most(e => e.lost)
  const one = (e: Entry | null, what: string, how: string) => e && <button className="proudest" onClick={() => onCreature(pages(e))}><Beast look={e.creature.look} room={[70, 70]} most={2} met /><span><small>{what}</small><b>{e.creature.name}</b><span className="hand">{how}</span></span></button>
  const h = guide.hoard, pockets = useMemo(() => { const every = slots(album, all).sets.flat(); return [0, 1, 2].map(r => filled(every.filter(x => x.rarity === r))) }, [album, all]), full = pockets.reduce((n, p) => n + p[0], 0), ways = h.came.filter(c => c.times).sort((a, b) => b.times - a.times), got = ways.reduce((n, c) => n + c.times, 0)
  const top = (of: (c: Mine) => number, some: Mine[] = all) => some.reduce<Mine | null>((a, c) => (of(c) > (a ? of(a) : 0) ? c : a), null)
  const dear = top(c => bestOf(c.copies)?.worth ?? 0), many = top(c => (c.count > 1 ? c.count : 0), all.filter(c => !FREE.has(c.name))), worn = (c: Mine) => Math.max(...c.copies.map(x => x.played)), old = top(worn)
  const held = (c: Mine | null, what: string, how: ReactNode) => c && <figure><small>{what}</small><PixelCard card={c.card} width={132} copy={bestOf(c.copies)} /><b>{c.name}</b><span className="hand">{how}</span></figure>
  const cards = (
    <div className="sheetlet records">
      <h2>The collection</h2>
      <dl><div><dt>Cards</dt><dd>{all.reduce((n, c) => n + c.count, 0).toLocaleString('en-US')}</dd></div><div><dt>Pockets full</dt><dd>{full.toLocaleString('en-US')}</dd></div><div><dt>Packs opened</dt><dd>{h.packs.toLocaleString('en-US')}</dd></div><div><dt>Foils, ever</dt><dd>{h.foils.toLocaleString('en-US')}</dd></div></dl>
      <div className="cabinet">{held(dear, 'Your dearest card', dear && <Coins n={bestOf(dear.copies)!.worth} />)}{held(many, 'The card you have most of', many && `${many.count} of them. Why?`)}{held(old, 'Played in the most duels', old && `${worn(old)} ${worn(old) === 1 ? 'duel' : 'duels'}`)}</div>
      <h3>Pockets full</h3>
      <ul className="shares">{['Commons', 'Uncommons', 'Rares'].map((name, i) => <Row key={name} name={name} share={pockets[i]} color={['#4a3a30', '#8496a5', '#c9982f'][i]} />)}</ul>
      <h3>And besides</h3>
      {rows([['Drafts entered', h.drafts], ['Prizes from the album', prizesHad(player).length], ['Cards sold', h.sold.toLocaleString('en-US')]])}
    </div>
  )
  const where = (
    <div className="sheetlet records">
      <h2>Where they came from</h2>
      <p className="tally"><b>{got.toLocaleString('en-US')}</b> cards have come this way</p>
      <ul className="shares ways">{ways.map(c => <li key={c.kind}><span>{WAYS[c.kind] ?? c.kind}</span><Fill of={[c.times, ways[0].times]} color="#8a5a2a" /><small>{c.times.toLocaleString('en-US')}</small></li>)}</ul>
      <p className="hand">{got > 1000 ? 'And you could tell where every one of them was the day it came.' : got > 200 ? 'It started with just the one, didn\u2019t it.' : 'It starts like this. Then there is a second shelf.'}</p>
    </div>
  )
  const left = (
    <div className="sheetlet records">
      <h2>Duels</h2>
      <dl><div><dt>Dueled</dt><dd>{s.duels}</dd></div><div><dt>Won</dt><dd>{s.won}</dd></div><div><dt>Lost</dt><dd>{s.lost}</dd></div><div><dt>Won of all</dt><dd>{decided ? `${Math.round((s.won / decided) * 100)}%` : '\u2013'}</dd></div></dl>
      {rows([['Won in a row, just now', s.streak], ['The most ever won in a row', s.longest], ...(s.drawn ? [['Nobody won', s.drawn] as [string, number]] : [])])}
      <h3>By color</h3>
      <ul className="shares">{COLORS.map(([c, name]) => <Row key={c} name={name} share={s.colors.get(c)!} color={COLOR_ACCENT[c]} />)}</ul>
      <h3>By strength</h3>
      <ul className="shares">{s.strengths.map((share, i) => <Row key={i} name={<span className="pips" aria-label={`Strength ${i + 1}`}>{'\u25c6'.repeat(i + 1)}</span>} share={share} color="#a8322a" />)}</ul>
      <div className="two">{one(known, 'The creature you meet most', `met ${known?.met} times`)}{one(sore, 'The one that beats you most', `lost to it ${sore?.lost === 1 ? 'once' : `${sore?.lost} times`}`)}</div>
    </div>
  )
  const right = (
    <div className="sheetlet records">
      <h2>And everything else</h2>
      {s.best ? (
        <button className="proudest" disabled={!best} onClick={() => best && onCreature(pages(best))}>
          {best ? <Beast look={best.creature.look} room={[96, 84]} most={3} met /> : null}
          <span><small>The best win</small><b>{(s.best.foe ?? s.best.creature).replace(/^the /, 'The ')}</b>{s.best.turns ? <span className="hand">in {s.best.turns} turns{s.best.deck ? `, with ${s.best.deck}` : ''}</span> : null}</span>
        </button>
      ) : <p className="hand">The best win goes here. No hurry.</p>}
      <h3>On the road</h3>
      {rows([['Gone on foot', distance(legs.far)], ['Of that, through water', distance(legs.waded)], ['Jumps', legs.jumps.toLocaleString('en-US')], ['Jumps in a row, at the most', legs.row], ['Holes fallen down', legs.falls], ['Things run into', legs.oofs], ['Ambushes parried', legs.parries], ['Towns seen', legs.towns.length]])}
      <p className="hand">{FEET.find(([most]) => legs.far < most)![1]}</p>
      <h3>In the purse and out of it</h3>
      {rows([['Coins that came', <Coins key="a" n={came} />], ['Coins that went', <Coins key="b" n={went} />], ['Bounties', times('bounty')], ['Drafts', placed(guide.drafts)], ['Tournaments', placed(guide.cups)]])}
    </div>
  )
  return <><div className="tools"><span className="hand">Kept since {new Date(guide.began).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })}.</span></div><div className="tome-body alone" style={sized(width)}><Volume pages={4} at={at} onGo={setAt} page={n => [cards, where, left, right][n]} /></div></>
}
const ordinal = (n: number) => `${n}${n === 1 ? 'st' : n === 2 ? 'nd' : n === 3 ? 'rd' : 'th'}`
const Row = ({ name, share, color }: { name: ReactNode; share: Share; color: string }) => <li className={share[1] ? undefined : 'untried'}><span>{name}</span><Fill of={share} color={color} /><small>{share[1] ? `${share[0]} of ${share[1]}` : 'not yet'}</small></li>
