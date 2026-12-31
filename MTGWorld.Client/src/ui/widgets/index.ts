import type { ComponentType } from 'react'
import type { Player } from '../../cards/world.ts'
import type { Game, Hud } from '../../game.ts'
import { hearsay } from '../first/Went.tsx'
import { timekeeper } from '../menu/Timekeeper.tsx'
import { tempersTold } from './tempers.tsx'
import { grudge, swagWon } from './things.tsx'
import { wild } from './wild.tsx'
import { Tracker } from '../bounties/Tracker.tsx'
import { ownShopKeeper } from './ownshop.tsx'
import { tidings } from './tidings.tsx'
import { ruleWatch } from './rulewatch.tsx'
import { herald } from '../guardian/Herald.tsx'
import { evening, hearts } from './night.tsx'
import { passerWidget } from './passer.tsx'
import { catchWidget } from './catch.tsx'
import { newGear } from './newgear.tsx'
import { wished } from './wished.tsx'
import { heard } from './voices.tsx'
import { Life } from '../deep/Life.tsx'
import { collecting } from './collecting.tsx'
import { emptied } from './emptied.tsx'

// Whatever stands at the edge of the screen while the player walks, past the bar, the map and the prompt: one to a line. A
// new one is a file beside this one, and its line here. They are drawn anew some ten times a second, with the hud. Where
// they stand is said with an Edge (ui/Edge.tsx): in a row with the others, never at a place of their own.

export interface WidgetProps { game: Game; hud: Hud; player: Player | null }
export interface Widget { name: string; component: ComponentType<WidgetProps> }

export const WIDGETS: Widget[] = [
  swagWon,
  grudge,
  tempersTold,
  wild,
  collecting,
  { name: 'bounties', component: Tracker },
  tidings,
  herald,
  ruleWatch,
  { name: 'hearts', component: hearts },
  { name: 'evening', component: evening },
  hearsay,
  timekeeper,
  newGear,
  wished,
  heard,
  catchWidget,
  { name: 'deep-life', component: Life },
  ownShopKeeper,
  passerWidget,
  emptied,
]
