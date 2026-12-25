import { lazy } from 'react'
import type { Screen, ScreenProps } from './screen.ts'

const Report = lazy(() => import('../aids/Report.tsx'))

/** A bug report from wherever in the world the player is. The pane sees to Escape itself, and asks before it throws words away. */
export const report: Screen = { name: 'report', button: { label: 'Report a bug', order: 90 }, component: ({ onClose, say }: ScreenProps) => <Report from="world" onClose={onClose} said={say} />, ownEscape: true }
