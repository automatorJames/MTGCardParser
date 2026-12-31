import { useEffect, useRef } from 'react'
import { paintCharacter } from '../../art/characters.ts'
import { callingOf, FIGURES, sexOfFigure, WOMAN } from '../../art/heroes/index.ts'
import './looks.css'

/** Somebody in that color, as they are in the world. */
function Figure({ color, figure }: { color: number; figure: number }) {
  const at = useRef<HTMLCanvasElement>(null)
  useEffect(() => { const c = at.current!, p = paintCharacter('hero', color, 'front', 0, false, false, figure); c.width = p.w; c.height = p.h; c.getContext('2d')!.putImageData(new ImageData(p.data, p.w, p.h), 0, 0) }, [color, figure])
  return <canvas ref={at} aria-hidden="true" />
}

/** The four a player of that color can look like, and what is said of the one they do. */
export function Looks({ color, figure, onFigure }: { color: number; figure: number; onFigure: (figure: number) => void }) {
  const is = callingOf(color, figure)
  return (
    <div className="looks">
      <div className="four" role="radiogroup" aria-label="What you look like">
        {FIGURES.map(f => { const { name } = callingOf(color, f), all = `${name}, a ${sexOfFigure(f) === WOMAN ? 'woman' : 'man'}`; return <button key={f} role="radio" aria-checked={f === figure} aria-label={all} title={all} onClick={() => onFigure(f)}><Figure color={color} figure={f} /></button> })}
      </div>
      <p><b>{is.name}.</b> {is.line}</p>
    </div>
  )
}
