import type { PropType } from '../../world/area.ts'
import type { Model } from '../models.ts'
import type { Sprite } from '../plants.ts'

// Whatever grows or stands about, past the first of them (which are in art/scenery.ts and art/plants.ts), one to a line. A
// new one is a file beside this one, and its line here. If it can't be jumped but looks it, it has a line in world/props.ts too.

export interface PropArt {
  type: PropType
  /** As a solid thing, of one skin, on the ground at the origin; it is turned about by chance. */
  solid?(region: number, variant: number): Model
  /** As a cutout. One that has both is solid unless the player has chosen to do without. */
  flat?(region: number, variant: number): Sprite
  /** For a cutout, whether it casts no shadow, being low and thin. */
  shadeless?: boolean
}

const PROPS = (): PropArt[] => [
]

let known: Map<PropType, PropArt> | null = null
export const propArt = (type: PropType): PropArt | undefined => (known ??= new Map(PROPS().map(p => [p.type, p]))).get(type)
