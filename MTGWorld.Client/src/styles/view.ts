import type { Area } from '../world/area.ts'
import type { Point } from '../world/path.ts'
import type { Sim } from '../world/sim.ts'

/** One way of drawing the world. The simulation neither knows nor cares which is in use, so they can be swapped mid-walk. */
export interface StyleView {
  load(area: Area): void
  frame(sim: Sim, dt: number): void
  resize(w: number, h: number): void
  /** Which way in the world the screen's right and up point. */
  axes(): { rx: number; ry: number; ux: number; uy: number }
  /** The place on the ground under a point of the screen. */
  pick(px: number, py: number): Point | null
  /** Where on the screen something `up` tiles above the ground stands. */
  project(x: number, y: number, up: number): Point | null
  zoom(by: number): void
  /** Turns the camera a step, where the style can. */
  turn?(by: number): void
  /** Steps through the style's own variations, and names the one now showing. */
  variant?(): string
  dispose(): void
}

export type StyleId = 'iso2d' | 'iso3d' | 'hd2d'
