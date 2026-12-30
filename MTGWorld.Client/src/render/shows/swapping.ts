/** An arrow, from its tail to its tip: over the cards it points right, and under them left. */
const ARROW = ['......#...', '......##..', '#########.', '......##..', '......#...']
const EDGE = '#2a2030', K = 3

/** The sign over the head of whoever wants to swap cards: two small cards that change places every so often, and an arrow each way. x and y are where their name would be written, in pixels: it is above that. */
export function swapSign(g: CanvasRenderingContext2D, x: number, y: number, clock: number, colors: readonly [string, string] = ['#e0b040', '#3f86c8']) {
  y -= 34
  const px = (u: number, v: number, w: number, h: number, c: string) => { g.fillStyle = c; g.fillRect(Math.round(x) + Math.round(u) * K, Math.round(y) + Math.round(v) * K, w * K, h * K) }
  // They lie still for a while and then change places, one before the other.
  const beat = clock % 4.4, at = (beat % 2.2) - 1.6, half = at < 0 ? 0 : at / 0.6, ease = half * half * (3 - 2 * half), way = beat < 2.2 ? 1 : -1, off = way * (1 - 2 * ease) * 4.5
  for (const [i, u] of [[1, off], [0, -off]] as const) {
    const v = -12 + (i ? 1 : -1) * Math.sin(half * Math.PI) * 1.4
    px(u - 4, v - 1, 8, 10, EDGE); px(u - 3, v, 6, 8, '#fff6dc'); px(u - 2, v + 1, 4, 3, colors[i]); px(u - 2, v + 5, 4, 1, '#b8a888')
  }
  for (const [v, back] of [[-19, false], [-1, true]] as const) {
    const dots = ARROW.flatMap((r, j) => [...r].flatMap((c, i) => (c === '#' ? [[back ? 5 - i : i - 5, v + j]] : [])))
    for (const [u, w] of dots) px(u - 1, w - 1, 3, 3, EDGE)
    for (const [u, w] of dots) px(u, w, 1, 1, '#ffe27a')
  }
}
