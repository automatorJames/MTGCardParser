import { hex } from '../../art/pixels.ts'
import type { Show } from './show.ts'

const PAINT = ['#4d9fe0', '#d9a845', '#c8573f', '#5f9a4c', '#f4ecd8']

/** What flies about at the paintings: wet paint, wind, and what is left of tiles. */
export function paintings(): Show {
  return {
    name: 'paintings',
    happened(h, over) {
      if (h.kind === 'splosh') PAINT.forEach((c, i) => over.burst(h.x, h.y, 7, hex(c), 2.4, 3 + i * 0.3, 6, 1))
      if (h.kind === 'snatched') { over.burst(h.x, h.y, 8, [255, 226, 150], 1.8, 1.8, 4, 1); over.cry(`${h.force}`, h.x, h.y, { up: 2.3, size: 24, color: '#ffe28a' }) }
      if (h.kind === 'untap') { for (let i = 0; i < 5; i++) over.ripple(h.x, h.y, 3 + i * 3); over.cry('Untap!', h.x, h.y, { up: 2.6, size: 34, color: '#cfe0ff' }) }
      if (h.kind === 'orbdown') { over.burst(h.x, h.y, 20, [200, 190, 150], 3, 3.4, 6); over.ripple(h.x, h.y, 2) }
      if (h.kind === 'destroyed') { over.burst(h.x, h.y, 14, [216, 112, 168], 2.4, 3, 5); over.cry('Destroyed!', h.x, h.y, { up: 2.4, size: 26, color: '#ff9ad0' }) }
      if (h.kind === 'balloon') over.burst(h.x, h.y, 12, [230, 214, 160], 2, 1, 6)
    },
  }
}
