import { useCallback, useMemo, useState } from 'react'
import { CardFace } from '@duel/decks/CardImage'
import { type BuilderGame, DeckBuilder } from '@duel/decks/DeckBuilder'
import type { Deck } from '@duel/decks/deck'
import type { PoolCard } from '@duel/decks/pool'
import '@duel/decks/decks.css'
import { DeckShelf, DeckVerdict } from '../cup/DeckShelf.tsx'
import { useFormat } from '../cup/format.ts'
import { Blamed, LawWords } from '../cup/Law.tsx'
import { type Blame, judge, stands } from '../cup/legal.ts'
import { useCards } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { current, decks, FREE, landOut, usePlayer, world } from './world.ts'

/** The duel's own deck builder, with the player's cards in it and the game's look on them. */
export default function Decks({ onClose }: { onClose: () => void }) {
  const player = usePlayer()!, { values } = useCards(), { id: playerId, deckId: carried, cards, released } = player, law = useFormat()
  const [open, setOpen] = useState<string | null>(() => (current()?.deckId ? String(current()!.deckId) : null))
  const has = useMemo(() => new Map(cards.map(c => [c.name, c.count])), [cards]), first = useMemo(() => new Map(cards.map(c => [c.name, c.copies[0]])), [cards])
  // What is wrong with a card in the open deck, asked for line by line: how many there are of it is said by the builder itself.
  const blame = useMemo(() => { let of: Deck | null = null, cards = new Map<string, Blame>(); return (name: string, deck: Deck) => { if (law && of !== deck) { of = deck; cards = judge(law, deck.main, deck.sideboard).cards } return cards.get(name) } }, [law])
  const game = useMemo((): BuilderGame => ({
    key: `world.${playerId}`,
    back: 'Back to the road',
    owned: name => (FREE.has(name) && landOut(name, released) ? Infinity : has.get(name) ?? 0),
    sets: [...new Set(cards.flatMap(c => c.copies.map(x => x.set)))],
    decks,
    picker: (_, open, onOpen) => <DeckShelf open={open} onOpen={onOpen} />,
    verdict: deck => <DeckVerdict deck={deck} />,
    remark: (name, deck) => { const why = blame(name, deck); return why && why !== 'many' ? <Blamed of={why} /> : null },
    only: law ? { label: 'Only cards legal in tournaments', title: law.word, passes: name => stands(law, name).most > 0 } : undefined,
    tools: (deck, dirty) => {
      const id = Number(deck.id)
      return id && id === carried ? <span className="carried">★ The deck you carry</span> : <button disabled={!id || dirty} title={dirty || !id ? 'Save it first' : 'Play with this deck from now on'} onClick={() => void world.carry(id)}>Carry this deck</button>
    },
    about: (card: PoolCard) => <>{FREE.has(card.name) ? (landOut(card.name, released) ? 'Free in any card shop' : 'Nobody here has heard of it yet') : <>You have {has.get(card.name) ?? 0} · shops ask <Coins n={values?.get(card.name)?.price ?? 0} /></>}<br /><LawWords name={card.name} /></>,
  }), [playerId, carried, has, cards, values, released, law, blame])
  const face = useCallback(({ card, width }: { card: PoolCard; width: number }) => <PixelCard card={card} width={width} copy={first.get(card.name)} />, [first])
  return (
    <div className="duel-ui">
      <CardFace.Provider value={face}>
        <DeckBuilder game={game} deckId={open ?? undefined} onOpen={setOpen} onExit={onClose} />
      </CardFace.Provider>
    </div>
  )
}
