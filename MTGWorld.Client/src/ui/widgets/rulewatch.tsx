import { useEffect, useRef } from 'react'
import { changeOf } from '../../cup/api.ts'
import { load, save } from '../../cards/state.ts'
import { bannerUp } from '../guardian/Herald.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** The number of the latest set whose rules the player knows. */
const KNOWN = 'tournament-rules'

/** Once after each set that takes cards out of the tournaments the player is told which. It waits until there is nothing else to be seen. */
function RuleWatch({ game, hud, player }: WidgetProps) {
  const asked = useRef(false)
  useEffect(() => {
    if (!player || asked.current) return
    const known = load<number>(KNOWN), now = player.released
    // A game from before there were tournaments begins to be told from here on; and nothing is new to whoever goes back.
    if (known === undefined || known > now) { save(KNOWN, now); return }
    const { sim } = game
    if (known === now || hud.encounter || sim.scene || sim.against || sim.speech || bannerUp() || document.querySelector('.sheet, .tome, .at-table, .found')) return
    asked.current = true
    changeOf(now, known).then(c => {
      save(KNOWN, now)
      if (c && c.left.length + c.banned.length + c.restricted.length > 0) sim.wants.push({ kind: 'open', screen: 'rules', with: { since: known } })
    }, () => {}).finally(() => { asked.current = false })
  })
  return null
}
export const ruleWatch: Widget = { name: 'tournament rules', component: RuleWatch }
