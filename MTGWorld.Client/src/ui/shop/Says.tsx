import { useLayoutEffect, useRef } from 'react'

/** As small as the words get before they are scrolled. */
const SMALLEST = 12.5

/** What somebody behind a counter says, in a bubble that is as high for a word as for a speech, so that nothing below it moves: what is too long for it is written smaller. How high is for the screen's style to say (--says). */
export function Says({ name, says, className }: { name?: string; says: string; className?: string }) {
  const at = useRef<HTMLSpanElement>(null)
  useLayoutEffect(() => {
    const el = at.current!
    el.style.fontSize = ''
    for (let n = parseFloat(getComputedStyle(el).fontSize) - 0.5; el.scrollHeight > el.clientHeight && n >= SMALLEST; n -= 0.5) el.style.fontSize = `${n}px`
  }, [says])
  return <blockquote key={says} className={`says${className ? ` ${className}` : ''}`}>{name ? <b>{name}</b> : null}<span ref={at}>{says}</span></blockquote>
}
