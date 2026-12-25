import { PACK_H } from '../../draft/wrapper.ts'
import { useCards } from '../../cards/hooks.ts'
import { Mark } from '../../cards/Copies.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { PackPicture } from '../packs/PackPicture.tsx'
import type { Prize } from '../../world/systems/bounties.ts'

/** What is paid for cards worth so much, as the server reckons it (BountyPrize.For). */
export const paysFor = (of: Prize, worth: number) => of.coins + Math.floor((worth * (of.share ?? 0)) / 100)

/** What a bounty pays, with the very card. */
export function Reward({ of, width, given }: { of: Prize; width: number; /** What the cards handed over were worth. */ given?: number }) {
  const { pool } = useCards(), card = of.card ? pool?.byName.get(of.card) : null
  return (
    <div className="bounty-pay">
      <Coins n={given === undefined ? of.coins : paysFor(of, given)} />
      {of.share && given === undefined ? <small>and {of.share}% of what the cards are worth</small> : null}
      {of.card ? <div className="prize-card" style={{ width, height: width * 1.396 }}>{card ? <><PixelCard card={card} width={width} offered /><Mark of={{ grade: 'Mint', foil: of.foil }} /></> : null}</div> : null}
      {of.pack ? <div className="bounty-pack"><PackPicture set={of.pack} name={of.packName ?? ''} scale={(width * 1.3) / PACK_H} /></div> : null}
    </div>
  )
}
