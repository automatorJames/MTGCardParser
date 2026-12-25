import { PACK_H } from '../../draft/wrapper.ts'
import { useCards } from '../../cards/hooks.ts'
import { Mark } from '../../cards/Copies.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { PackPicture } from '../packs/PackPicture.tsx'
import type { Prize } from '../../world/systems/bounties.ts'

/** What a bounty pays, with the very card. */
export function Reward({ of, width }: { of: Prize; width: number }) {
  const { pool } = useCards(), card = of.card ? pool?.byName.get(of.card) : null
  return (
    <div className="bounty-pay">
      <Coins n={of.coins} />
      {of.card ? <div className="prize-card" style={{ width, height: width * 1.396 }}>{card ? <><PixelCard card={card} width={width} offered /><Mark of={{ grade: 'Mint', foil: of.foil }} /></> : null}</div> : null}
      {of.pack ? <div className="bounty-pack"><PackPicture set={of.pack} name={of.packName ?? ''} scale={(width * 1.3) / PACK_H} /></div> : null}
    </div>
  )
}
