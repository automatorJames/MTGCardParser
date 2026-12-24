import { pick, type Rng } from './rng.ts'

const FIRST = [
  ['Sun', 'Bright', 'Alder', 'Haven', 'Gold', 'Lark', 'Bell', 'Fair'],
  ['Tide', 'Pearl', 'Gull', 'Mist', 'Coral', 'Drift', 'Azure', 'Salt'],
  ['Grim', 'Mire', 'Crow', 'Hollow', 'Rot', 'Dusk', 'Gall', 'Wight'],
  ['Ember', 'Iron', 'Ash', 'Flint', 'Scar', 'Forge', 'Cinder', 'Red'],
  ['Moss', 'Fern', 'Oak', 'Briar', 'Elder', 'Thorn', 'Willow', 'Stag'],
  ['Heather', 'Curlew', 'Gorse', 'Lonely', 'Whin', 'Plover', 'Lantern', 'Windy'],
  ['Bleak', 'Glass', 'Dry', 'Pale', 'Far', 'Last', 'Chalk', 'Still'],
  ['Cog', 'Rust', 'Tin', 'Brass', 'Spindle', 'Crank', 'Copper', 'Tinker'],
]
const LAST = [
  ['field', 'mere', 'stead', 'ton', 'march', 'dale'],
  ['haven', 'quay', 'reach', 'port', 'wick', 'sound'],
  ['fen', 'grave', 'moor', 'marsh', 'wold', 'barrow'],
  ['hold', 'crag', 'gate', 'pit', 'ridge', 'fell'],
  ['grove', 'wood', 'hollow', 'glen', 'root', 'shade'],
  ['rest', 'halt', 'cross', 'stone', 'end', 'inn'],
  ['well', 'post', 'watch', 'camp', 'halt', 'water'],
  ['yard', 'mill', 'wheel', 'heap', 'gate', 'works'],
]
export const KEEPS = ['The Dawn Citadel', 'The Tidal Spire', 'The Bone Keep', 'The Cinder Hold', 'The Rootwood Hall']
const DUNGEONS = ['Sunken Vault', 'Whispering Crypt', 'Shattered Mine', 'Drowned Archive', 'Hollow Barrow',
  'Moonless Stair', 'Gilded Tomb', 'Weeping Cave', 'Silent Foundry', 'Tangled Pit', 'Forgotten Cellar', 'Crooked Stair', 'Buried Clock', 'Lampless Hall', 'Echoing Well', 'Old King\u2019s Pantry']

const SHRINES = ['The Standing Stones', 'The Oathring', 'The Moonwell Circle', 'The Old Judges', 'The Duelists\u2019 Ring', 'The Silent Nine', 'The Sundered Ring',
  'The Patient Stones', 'The Seven and Two', 'The Leaning Court', 'The Quiet Bench', 'The Traveler\u2019s Ring', 'The Nine Aunts']
export const shrineName = (n: number) => SHRINES[n % SHRINES.length]

export function townName(r: Rng, region: number, used: Set<string>): string {
  for (;;) {
    const name = pick(r, FIRST[region]) + pick(r, LAST[region])
    if (!used.has(name)) { used.add(name); return name }
  }
}

export const dungeonName = (n: number) => 'The ' + DUNGEONS[n % DUNGEONS.length]
