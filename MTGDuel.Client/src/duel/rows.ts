/** How many go into each row, where no more than most fit into one: as few rows as will do, and as nearly the same number in each as can be, the longer ones first. */
export function evenRows(n: number, most: number): number[] {
  if (n <= 0) return []
  const rows = Math.ceil(n / Math.max(1, Math.floor(most)))
  return Array.from({ length: rows }, (_, r) => Math.floor(n / rows) + (r < n % rows ? 1 : 0))
}

/**
 * Lays what is in a wrapping row (display: flex; flex-wrap: wrap) out in even rows, so that none is left with one or two cards under a long one:
 * <div ref={evenly}>. The cards in it are to be equally wide. A row that is shorter by one is centered if the element's own style centers its rows.
 * It is laid out anew when cards come or go and when there is another width to fill.
 */
export function evenly(el: HTMLElement | null): (() => void) | undefined {
  if (!el) return
  const lay = () => {
    const kids = [...el.children] as HTMLElement[]
    // First as its own style has it, which is what there is to measure.
    el.style.display = el.style.gridTemplateColumns = ''
    for (const k of kids) k.style.gridColumn = ''
    if (kids.length < 2) return
    const style = getComputedStyle(el), gap = parseFloat(style.columnGap) || 0, one = Math.max(...kids.map(k => k.offsetWidth))
    const wide = el.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight), rows = evenRows(kids.length, (wide + gap + 0.5) / (one + gap))
    // All in one row, or one to a row, is even as it is.
    if (rows.length < 2 || rows[0] < 2 || one <= gap) return
    // Each card has two columns, so that a row can stand half a card further in.
    el.style.gridTemplateColumns = `repeat(${rows[0] * 2}, ${(one - gap) / 2}px)`
    el.style.display = 'grid'
    const centered = style.justifyContent.includes('center')
    let i = 0
    for (const n of rows) for (let c = 0; c < n; c++) kids[i++].style.gridColumn = `${1 + (centered ? rows[0] - n : 0) + c * 2} / span 2`
  }
  lay()
  const size = new ResizeObserver(lay), cards = new MutationObserver(lay)
  size.observe(el); cards.observe(el, { childList: true }); addEventListener('resize', lay)
  return () => { size.disconnect(); cards.disconnect(); removeEventListener('resize', lay) }
}
