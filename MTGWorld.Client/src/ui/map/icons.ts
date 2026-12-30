import { COLOR_ACCENT } from '../../art/palette.ts'
import { hex, lit, type RGB } from '../../art/pixels.ts'
import type { Site, Territory } from '../../world/area.ts'

// The little pictures on the big map. A letter is a color: o the outline, w wall, W its lit side, r roof, R its lit side, d dark, g gold, f a flag, F its fold.

const PICTURES = {
  town: ['......o......', '.....oRo.....', '..o.oRRro.o..', '.oRooRrroooo.', 'oRRroWwwoRRro', 'oWWwoWdwoWWwo', 'oWdwoWdwoWdwo', 'ooooooooooooo'],
  castle: ['......offo...', '......offFo..', '......offo...', '......oo.....', '.oo.o.oo.o.oo', 'oWwoWwWwwowWo', 'oWwwWwwwwwwwo', '.oWwwwwwwwwo.', '.oWwwdddwwwo.', '.oWwwdddwwwo.', '.ooooooooooo.'],
  keep: ['.......offo.....', '.......offffo...', '.......offo.....', '......oroo......', '.....oRrro......', '.o...oRrro...o..', 'oRo..oWwwo..oRo.', 'oRro.oWdwo.oRrro', 'oWwo.oWwwo.oWwwo', 'oWwooowwwoooWwwo', 'oWwwwwwwwwwwwwwo', 'oWdwwwdddwwwdwwo', 'oWwwwwdddwwwwwwo', 'oooooooooooooooo'],
  dungeon: ['...ooooo...', '..oWwwwwo..', '.oWwdddwwo.', '.oWdddddwo.', '.oWdddddwo.', 'ooooooooooo'],
  shrine: ['....oo.....', 'oo.oWwo.oo.', 'oWooWwooWwo', 'oWooWwooWwo', 'oWooWwooWwo', '.oooooooooo'],
  landmark: ['....o....', '...ogo...', 'ooogggooo', '.oggggGo.', '..ogggo..', '.oggoGgo.', '.oo...oo.'],
  shut: ['.oooooooo.', 'oWwwwwwwwo', 'oWdgdgdgwo', 'oWdgdgdgwo', 'oWdgdgdgwo', 'oWdgdgdgwo', 'oooooooooo'],
  open: ['.oooooooo.', 'oWwwwwwwwo', 'oWwGGGGwwo', 'oWGGGGGGwo', 'oWGGGGGGwo', 'oWGGGGGGwo', 'ooo....ooo'],
  tent: ['...o....', '..ofo...', '.offFo..', '.offFFo.', 'offodFFo', 'offodFFo', 'oooooooo'],
  home: ['......oo..', '..o...oo..', '.oRo.oro..', 'oRRRorrro.', 'oRRrrrrrro', '.oWWwwwwo.', '.oWddwGwo.', '.oWddwwwo.', '.oooooooo.'],
  heart: ['.oo.oo.', 'offoffo', 'offfffo', 'ofFFFfo', '.oFFFo.', '..oFo..', '...o...'],
} as const
export type Picture = keyof typeof PICTURES

const pixel = new Map<string, HTMLCanvasElement>()
/** One of them in a land's colors, a pixel to a pixel. */
export function icon(of: Picture, color: string, roof = '#b5553c'): HTMLCanvasElement {
  const key = `${of}/${color}/${roof}`
  let c = pixel.get(key)
  if (c) return c
  const rows = PICTURES[of], f = hex(color), r = hex(roof), stone: RGB = [214, 202, 180]
  const ink: Record<string, RGB> = { o: [38, 26, 40], w: lit(stone, 0.8), W: lit(stone, 1.1), r: lit(r, 0.8), R: lit(r, 1.1), d: [52, 36, 52], g: [240, 200, 90], G: of === 'open' ? [150, 214, 120] : [206, 156, 56], f, F: lit(f, 0.74) }
  c = document.createElement('canvas')
  c.width = Math.max(...rows.map(s => s.length))
  c.height = rows.length
  const g = c.getContext('2d')!
  rows.forEach((row, y) => [...row].forEach((ch, x) => { if (ch !== '.') { g.fillStyle = `rgb(${ink[ch].map(Math.round).join()})`; g.fillRect(x, y, 1, 1) } }))
  pixel.set(key, c)
  return c
}

/** What stands for a place, if it has a picture of its own. */
export function iconOf(s: Site, list: readonly Territory[]): HTMLCanvasElement | null {
  const color = COLOR_ACCENT[(s.territory && list[s.territory - 1]?.owner) ?? s.region] ?? COLOR_ACCENT[s.region]
  switch (s.kind) {
    case 'town': return icon('town', color, ['#c9973a', '#2f78a8', '#5a3d78', '#a83a26', '#4f7a35', '#8f5a90', '#6fa39c', '#8f5230', '#5f9a90'][s.region])
    case 'castle': return icon('castle', color)
    case 'keep': return icon('keep', color, color)
    case 'dungeon': case 'shrine': case 'landmark': return icon(s.kind as Picture, color)
    case 'home': return icon('home', color, '#a08050')
    case 'pass': return icon(s.pass!.closed ? 'shut' : 'open', color)
    default: return null
  }
}
