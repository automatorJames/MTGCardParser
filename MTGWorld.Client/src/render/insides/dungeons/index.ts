import type { Area } from '../../../world/area.ts'
import type { KindName } from '../../../world/dungeons/deep.ts'
import type { InsideKind } from '../inside.ts'
import { crypt } from './crypt.ts'
import { DeepInside, type Style } from './frame.ts'
import { library } from './library.ts'

// How each kind of dungeon looks (world/dungeons), one to a line.

const STYLES = (): Record<KindName, Style> => ({
  crypt,
  library,
  catacomb: crypt,
  foundry: crypt,
  cellar: crypt,
  archive: crypt,
})
let known: Record<KindName, Style> | null = null
const styleOf = (area: Area): Style => (known ??= STYLES())[area.deep!.kind]

export const deep: InsideKind = {
  plan: 'deep',
  make: (area, skins) => new DeepInside(area, skins, styleOf(area)),
  mood: area => styleOf(area).mood,
}
