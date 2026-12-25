import { useState } from 'react'
import { ReportDialog } from '@duel/duel/components/BugReport'
import { REPORT_KINDS, WORLD_KIND } from '@duel/duel/reportKinds'
import type { BugReportSaved } from '@duel/duel'
import '@duel/duel/duel.css'
import { call, current } from '../../cards/world.ts'
import { context } from './where.ts'
import './aids.css'

/** Away from the table it is the world first, and then what else a duel may have left one with. */
const KINDS = [WORLD_KIND, ...REPORT_KINDS]

/** The duel screen's own way to report a bug, from the open world, a town or the menu: with where the player stands, and what has gone wrong on the page. */
export default function Report({ from, onClose, said }: { from: 'world' | 'menu'; onClose: () => void; said?: (text: string) => void }) {
  const [about] = useState(() => context(from)), [saved, setSaved] = useState<string | null>(null)
  if (saved) return <div className="reporting done" role="status"><p>Saved. Thank you!</p><small>{saved}</small><button className="go" autoFocus onClick={onClose}>Close</button></div>
  return (
    <div className="duel-ui reporting">
      <ReportDialog kinds={KINDS} context={about} hint={about.world ? `Saved with where you are (${about.world.place}), the map\u2019s number and what went wrong on the page.` : 'Saved with what went wrong on the page.'}
        send={report => call<BugReportSaved>('report', 'POST', { player: current()?.id ?? null, ...report })}
        onClose={file => { if (!file) onClose(); else if (said) { said('The report is saved. Thank you!'); onClose() } else setSaved(file) }} />
    </div>
  )
}
