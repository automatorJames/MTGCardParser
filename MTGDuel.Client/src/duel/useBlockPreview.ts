import { useMemo } from 'react'
import { previewAttacked, previewBlocks, type BlockPreview } from './combat'
import { useDuel } from './store'

/** While the player is declaring blockers: what the blocks so far would do. Else in combat: what the planeswalkers attacked would lose (null otherwise). */
export function useBlockPreview(): BlockPreview | null {
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const blocks = useDuel((s) => s.ui.blocks)
  return useMemo(() => {
    const me = view?.players.find((p) => p.id === view.viewer)
    if (!view || !me) return null
    if (prompt?.kind !== 'blockers' || prompt.player !== view.viewer) return previewAttacked(view.objects, view.step, me.life)
    return previewBlocks(view.objects, blocks, me.life)
  }, [prompt, view, blocks])
}
