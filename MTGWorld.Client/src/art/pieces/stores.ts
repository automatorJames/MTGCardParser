import { CELLAR } from '../stores/cellar.ts'
import { FORGE } from '../stores/forge.ts'
import { GUILD } from '../stores/guild.ts'
import { SLOTS } from '../stores/slots.ts'
import { HOMES } from '../stores/homes.ts'
import { TIDE } from '../stores/tide.ts'
import { TREE } from '../stores/tree.ts'
import { COG } from '../stores/cog.ts'
import { DIG } from '../stores/dig.ts'
import { VEND } from '../stores/vend.ts'
import { WOOL } from '../stores/wool.ts'
import type { PieceArt } from './index.ts'

/** What stands in the stores of the lands (world/shops/layouts.ts), a file to a land, what stands in all of them, and in the inns and houses. */
export const STORES: PieceArt[] = [...SLOTS, ...GUILD, ...TIDE, ...CELLAR, ...FORGE, ...TREE, ...WOOL, ...DIG, ...COG, ...VEND, ...HOMES]
