import type { Pixels } from '../pixels.ts'
import { littleOnes, passerPictures } from './small.ts'

/** All the pictures on one sheet, and where on it each is: left, top, width and height, in pixels. */
export interface Sheet { canvas: HTMLCanvasElement; at: Map<string, readonly [number, number, number, number]>; size: number }
export const SHEET = 512

let pictures: Record<string, Pixels> | null = null
export const picture = (name: string): Pixels => (pictures ??= { ...littleOnes(), ...passerPictures() })[name]

/** Where each goes: in rows, the tallest first, with a pixel between them. */
export function laid(all: Record<string, { w: number; h: number }>): Sheet['at'] {
  const at: Sheet['at'] = new Map()
  let x = 1, y = 1, row = 0
  for (const [name, p] of Object.entries(all).sort((a, b) => b[1].h - a[1].h)) {
    if (x + p.w + 1 > SHEET) { x = 1; y += row + 1; row = 0 }
    at.set(name, [x, y, p.w, p.h])
    x += p.w + 1; row = Math.max(row, p.h)
  }
  if (y + row > SHEET) throw new Error('the sheet of small pictures is full')
  return at
}
let made: Sheet | null = null
export function sheet(): Sheet {
  if (made) return made
  picture('dot')
  const canvas = document.createElement('canvas'), at = laid(pictures!), g = (canvas.width = canvas.height = SHEET, canvas.getContext('2d')!)
  for (const [name, [x, y]] of at) { const p = pictures![name]; g.putImageData(new ImageData(p.data, p.w, p.h), x, y) }
  return (made = { canvas, at, size: SHEET })
}
