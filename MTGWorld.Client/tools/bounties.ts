import { writeFileSync } from 'node:fs'
import { bountiesJson } from '../src/world/bounties/json.ts'

// npm run bounties: writes the bounties out for the game's server, after any change to src/world/bounties or to a creature's strength or life.
writeFileSync(new URL('../../MTGWorld.Server/Bounties/bounties.json', import.meta.url), bountiesJson())
