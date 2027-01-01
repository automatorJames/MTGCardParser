import { pictures, type ReplayFrame, ReplayView } from '@duel/duel'
import { pixels } from '../../cards/PixelCard.tsx'

// Drawn as at the table (cards/Table.tsx).
pictures.art = pixels
pictures.scans = false

/** A game of a draft, looked at again on the duel's own screen. */
export default function Replay({ game, title, load, onExit }: { game: number; title: string; load: (reveal: boolean) => Promise<ReplayFrame[]>; onExit: () => void }) {
  return <div className="duel-ui at-table replaying"><ReplayView game={game} load={(_, reveal) => load(reveal)} onExit={onExit} exitLabel="Back to the records" title={<b>{title}</b>} /></div>
}
