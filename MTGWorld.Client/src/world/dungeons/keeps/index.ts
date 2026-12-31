import { Black, Blue, Colorless, Green, Red, White } from '../../area.ts'
import type { KeepKind, Kind } from '../deep.ts'
import { bones } from './bones.ts'
import { cinders } from './cinders.ts'
import { citadel } from './citadel.ts'
import { engine } from './engine.ts'
import { rootwood } from './rootwood.ts'
import { spire } from './spire.ts'

// The six keeps, one to a line, and whose land each is in.

export const KEEP_KINDS = (): Kind[] => [citadel, spire, bones, cinders, rootwood, engine]
export const KEEP_OF: Partial<Record<number, KeepKind>> = { [White]: 'citadel', [Blue]: 'spire', [Black]: 'bones', [Red]: 'cinders', [Green]: 'rootwood', [Colorless]: 'engine' }
