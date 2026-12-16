import { useMemo } from 'react'
import { previewBlocks, type BlockPreview } from './combat'
import { useDuel } from './store'

/** While the player is declaring blockers: what the blocks so far would do (null otherwise). */
export function useBlockPreview(): BlockPreview | null {
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const blocks = useDuel((s) => s.ui.blocks)
  return useMemo(() => {
    if (prompt?.kind !== 'blockers' || !view || prompt.player !== view.viewer) return null
    const me = view.players.find((p) => p.id === view.viewer)
    return me ? previewBlocks(view.objects, blocks, me.life) : null
  }, [prompt, view, blocks])
}
