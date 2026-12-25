import { useEffect, useRef } from 'react'
import { frameOf, paintBeast } from '../../art/bestiary.ts'
import { CLICK, CROUCH, paintCharacter, TUCK, type View } from '../../art/characters.ts'
import type { Pixels, RGB } from '../../art/pixels.ts'

// The picture behind the menu: the castle of the color one picks, out of the game itself (public/title, 1920 by 1080, with
// nobody in it), and on it, drawn by the page, someone in that color who looks to where the cursor is, a creature going to
// and fro, and whatever drifts in the air there. It costs next to nothing, as the world itself isn't running yet.

export const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']
const WIDE = 1920, HIGH = 1080, FPS = 30
/** How large a pixel of someone standing before the castle is, in the picture's own. */
const W = 3.5, H = 3.65

interface Scene {
  /** Where the hero's feet are. */
  hero: [x: number, y: number]
  /** The creature, and the line it goes along. */
  look: string; from: number; to: number; y: number; pace: number
  /** What is in the air, which way it goes in a second, how large it is, and whether it shines. */
  air: string[]; drift: [number, number]; size: number; shines?: boolean
  /** How much light falls on them. */
  light: RGB
}
const SCENES: Scene[] = [
  { hero: [960, 545], look: 'savannahLions', from: 890, to: 1360, y: 775, pace: 75, air: ['#fffbe0', '#ffe9a0', '#ffffff'], drift: [26, -9], size: 4, light: [1, 1, 0.94] },
  { hero: [960, 560], look: 'lordOfAtlantis', from: 620, to: 1180, y: 740, pace: 60, air: ['#e8fbff', '#a9e8ff'], drift: [16, -22], size: 4, light: [0.94, 1, 1] },
  { hero: [960, 560], look: 'nightmare', from: 700, to: 1220, y: 730, pace: 85, air: ['#b6ff8a', '#7be07a', '#c9a6ff'], drift: [9, -13], size: 4, shines: true, light: [0.62, 0.6, 0.76] },
  { hero: [960, 560], look: 'hurloonMinotaur', from: 660, to: 1050, y: 745, pace: 60, air: ['#ffb347', '#ff7a2c', '#ffe08a'], drift: [20, -58], size: 4, shines: true, light: [1, 0.88, 0.8] },
  { hero: [960, 575], look: 'grizzlyBears', from: 1070, to: 1330, y: 735, pace: 45, air: ['#dff0a0', '#a8d468', '#fff3b0'], drift: [-22, 17], size: 5, light: [0.96, 1, 0.92] },
]

const cells = new Map<string, HTMLCanvasElement>()
function cell(key: string, light: RGB, paint: () => Pixels): HTMLCanvasElement {
  let c = cells.get(key)
  if (!c) {
    const p = paint(), data = new Uint8ClampedArray(p.data)
    for (let i = 0; i < data.length; i += 4) for (let k = 0; k < 3; k++) data[i + k] *= light[k]
    c = document.createElement('canvas')
    c.width = p.w; c.height = p.h
    c.getContext('2d')!.putImageData(new ImageData(data, p.w, p.h), 0, 0)
    cells.set(key, c)
  }
  return c
}

/** Seen from which side someone is who looks along (dx, dy), and whether mirrored. */
function seen(dx: number, dy: number): [View, boolean] {
  const across = Math.abs(dx), left = dx < 0
  return across < Math.abs(dy) * 0.42 ? [dy < 0 ? 'back' : 'front', false] : dy < -across * 0.5 ? ['away', left] : dy > across * 0.5 ? ['quarter', left] : ['side', left]
}

export function Title({ color }: { color: number }) {
  const canvas = useRef<HTMLCanvasElement>(null), picked = useRef(color)
  useEffect(() => { picked.current = color }, [color])
  useEffect(() => {
    const c = canvas.current!, g = c.getContext('2d')!, still = matchMedia('(prefers-reduced-motion: reduce)').matches
    let asked = 0, was = 0, now = 0, shown = picked.current, since = still ? 9 : 0.35, cursor: [number, number] | null = null
    const specks = Array.from({ length: 70 }, () => ({ x: Math.random() * WIDE, y: Math.random() * HIGH, k: Math.random(), of: Math.random() }))
    const point = (e: PointerEvent) => { cursor = [e.clientX, e.clientY] }
    const stand = (img: HTMLCanvasElement, x: number, y: number, w: number, h: number, up: number, mirrored: boolean) => {
      g.fillStyle = `rgba(16, 10, 28, ${0.34 / (1 + up / 90)})`
      g.beginPath(); g.ellipse(x, y, (w * 0.36) / (1 + up / 200), h * 0.075, 0, 0, Math.PI * 2); g.fill()
      g.save()
      g.translate(x, y - up + h * 0.05)
      if (mirrored) g.scale(-1, 1)
      g.drawImage(img, -w / 2, -h, w, h)
      g.restore()
    }
    const frame = (at: number) => {
      asked = still ? 0 : requestAnimationFrame(frame)
      if (at - was < 1000 / FPS - 3) return
      const dt = Math.min(0.1, (at - was) / 1000)
      was = at; now += dt; since += dt
      if (picked.current !== shown) { shown = picked.current; since = 0 }
      const w = c.clientWidth, h = c.clientHeight
      if (c.width !== w || c.height !== h) { c.width = w; c.height = h }
      // As the picture lies: it covers the page, from its middle.
      const k = Math.max(w / WIDE, h / HIGH), ox = (w - WIDE * k) / 2, oy = (h - HIGH * k) / 2, s = SCENES[shown], { light } = s
      g.setTransform(1, 0, 0, 1, 0, 0)
      g.clearRect(0, 0, w, h)
      g.setTransform(k, 0, 0, k, ox, oy)
      g.imageSmoothingEnabled = false
      // They come in from above, one after the other, and land.
      const fall = (from: number) => Math.max(0, 1 - Math.max(0, since - from) / 0.32)
      const [hx, hy] = s.hero, first = fall(0.08)
      if (since > 0.08) {
        // Now and then there is a hop in it.
        const beat = now % 9, hop = since > 2 && beat < 0.55 ? Math.sin((beat / 0.55) * Math.PI) * 46 : 0, landed = since - 0.4
        const [dx, dy] = cursor ? [(cursor[0] - ox) / k - hx, (cursor[1] - oy) / k - (hy - 50)] : [0, 1], [view, left] = hop ? ['side' as View, dx < 0] : seen(dx, dy)
        const step = first > 0 ? TUCK : landed < 0.13 || (hop === 0 && beat > 0.55 && beat < 0.65 && since > 2) ? CROUCH : hop ? CLICK : 0
        stand(cell(`${shown}/${view}/${step}/${left}`, light, () => paintCharacter('hero', shown, view, step, left)), hx, hy, 20 * W, 27 * H, first * first * 420 + hop, left)
      }
      const other = fall(0.3), length = s.to - s.from, gone = (now * s.pace) % (length * 2 + s.pace * 5), rest = s.pace * 2.5
      if (since > 0.3) {
        // To the one end, a rest, back to the other, and a rest.
        const there = gone < length, waits = (gone >= length && gone < length + rest) || gone >= length * 2 + rest
        const x = there ? s.from + gone : gone < length + rest ? s.to : gone < length * 2 + rest ? s.to - (gone - length - rest) : s.from
        const f = frameOf(s.look), left = !(gone < length + rest), step = waits ? 0 : Math.floor(now * 7) % 4, near = 1.12
        stand(cell(`${s.look}/${step}`, light, () => paintBeast(s.look, 'side', step)), x, s.y, f.w * f.k * W * near, f.h * f.k * H * near, other * other * 420, left)
      }
      for (const m of specks) {
        const slow = 0.5 + m.k * 0.8
        m.x = (m.x + (s.drift[0] * slow + Math.sin(now * 0.9 + m.of * 40) * 9) * dt + WIDE) % WIDE
        m.y = (m.y + (s.drift[1] * slow + Math.cos(now * 0.7 + m.of * 60) * 6) * dt + HIGH) % HIGH
        const size = s.size * (0.6 + m.k), alpha = Math.max(0, Math.sin(now * (0.5 + m.k) + m.of * 30)) * (s.shines ? 0.9 : 0.62) * Math.min(1, since)
        g.fillStyle = s.air[Math.floor(m.of * s.air.length)]
        if (s.shines) { g.globalAlpha = alpha * 0.2; g.fillRect(m.x - size, m.y - size, size * 3, size * 3) }
        g.globalAlpha = alpha
        g.fillRect(m.x, m.y, size, size)
      }
      g.globalAlpha = 1
    }
    addEventListener('pointermove', point, { passive: true })
    asked = requestAnimationFrame(frame)
    return () => { cancelAnimationFrame(asked); removeEventListener('pointermove', point) }
  }, [])
  return (
    <div className="title" aria-hidden="true">
      {/* All five are there from the start, so that changing color fades from one to the next with nothing to wait for. */}
      {COLORS.map((name, i) => <img key={name} src={`/title/${name.toLowerCase()}.jpg`} alt="" className={i === color ? 'shown' : undefined} />)}
      <canvas ref={canvas} />
    </div>
  )
}
