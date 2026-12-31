import type { Area } from '../../../world/area.ts'
import type { KindName } from '../../../world/dungeons/deep.ts'
import type { RGB } from '../../../art/pixels.ts'
import type { InsideKind, Light } from '../inside.ts'
import { archive } from './archive.ts'
import { daylight } from './castle.ts'
import { catacomb } from './catacomb.ts'
import { cellar } from './cellar.ts'
import { crypt } from './crypt.ts'
import { foundry } from './foundry.ts'
import { DeepInside, type Style } from './frame.ts'
import { hive } from './hive.ts'
import { library } from './library.ts'
import { bones } from './keeps/bones.ts'
import { cinders } from './keeps/cinders.ts'
import { citadel } from './keeps/citadel.ts'
import { engine } from './keeps/engine.ts'
import { rootwood } from './keeps/rootwood.ts'
import { spire } from './keeps/spire.ts'

// How each kind of dungeon looks (world/dungeons), one to a line.

const STYLES = (): Record<KindName, Style> => ({
  crypt,
  library,
  catacomb,
  foundry,
  cellar,
  archive,
  hive,
  citadel,
  spire,
  bones,
  cinders,
  rootwood,
  engine,
})
let known: Record<KindName, Style> | null = null
const styleOf = (area: Area): Style => (known ??= STYLES())[area.deep!.kind]

/** One light on its way to being another. */
function between(a: Light, b: Light, k: number): Light {
  const n = (u: number, v: number) => u + (v - u) * k, c = (u: RGB, v: RGB): RGB => [n(u[0], v[0]), n(u[1], v[1]), n(u[2], v[2])]
  return { light: c(a.light, b.light), sky: c(a.sky, b.sky), bright: n(a.bright, b.bright), fog: c(a.fog, b.fog), haze: n(a.haze, b.haze), mote: k < 0.5 ? a.mote : b.mote, moteFall: n(a.moteFall, b.moteFall), motes: n(a.motes, b.motes) }
}

export const deep: InsideKind = {
  plan: 'deep',
  make: (area, skins) => new DeepInside(area, skins, styleOf(area)),
  mood(area, x, y) {
    const { mood, other } = styleOf(area), k = other?.at(area.deep!, x, y) ?? 0
    return area.deep!.castle ? daylight(mood) : k ? between(mood, other!.mood, k) : mood
  },
  // Lords are as tall as their halls, and so are some who lodge with them.
  back(area, x, y) {
    let most = 0
    for (const o of area.deep!.keep ? area.deep!.rooms : []) if (o.role === 'boss' || o.role === 'lodger') most = Math.max(most, Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))
    return most
  },
}
