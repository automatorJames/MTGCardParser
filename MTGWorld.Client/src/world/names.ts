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
  ['Argent', 'Prism', 'Quartz', 'Silver', 'Mirror', 'Zinc', 'Plumb', 'Lens'],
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
  ['dial', 'vault', 'frame', 'axle', 'span', 'spire'],
]
/** By land; no-man's land has none. */
export const KEEPS: Partial<Record<number, string>> = { 0: 'The Dawn Citadel', 1: 'The Tidal Spire', 2: 'The Bone Keep', 3: 'The Cinder Hold', 4: 'The Rootwood Hall', 8: 'The Quiet Engine' }
const DUNGEONS = ['Sunken Vault', 'Whispering Crypt', 'Shattered Mine', 'Drowned Archive', 'Hollow Barrow',
  'Moonless Stair', 'Gilded Tomb', 'Weeping Cave', 'Silent Foundry', 'Tangled Pit', 'Forgotten Cellar', 'Crooked Stair', 'Buried Clock', 'Lampless Hall', 'Echoing Well', 'Old King\u2019s Pantry']

const SHRINES = ['The Standing Stones', 'The Oathring', 'The Moonwell Circle', 'The Old Judges', 'The Duelists\u2019 Ring', 'The Silent Nine', 'The Sundered Ring',
  'The Patient Stones', 'The Seven and Two', 'The Leaning Court', 'The Quiet Bench', 'The Traveler\u2019s Ring', 'The Nine Aunts',
  'The Waiting Room', 'The Stone Supper', 'The Held Breath', 'The Late Dancers', 'The Shy Giants', 'The Committee', 'The Broken Crown', 'The Hen and Chicks', 'The Long Pause', 'The Gray Choir', 'The Toothless Grin', 'The Unlit Candles', 'The Old Argument', 'The Sunday Hats', 'The Almost Circle']
export const shrineName = (n: number) => SHRINES[n % SHRINES.length]

export function townName(r: Rng, region: number, used: Set<string>): string {
  for (;;) {
    const name = pick(r, FIRST[region]) + pick(r, LAST[region])
    if (!used.has(name)) { used.add(name); return name }
  }
}

/** What lies under a land is named for what is down there (dungeons/); under no-man's land it is anybody's guess. */
const BELOW: Partial<Record<number, string[]>> = {
  0: ['Belfry Below', 'Chapel of Second Chimes', 'Crypt of the Unrung Bell', 'Quiet Carillon', 'Vesper Vault'],
  1: ['Sunken Stacks', 'Drowned Reading Room', 'Library of Overdue Tides', 'Waterlogged Wing', 'Damp Annex'],
  2: ['One-Candle Catacomb', 'Guttering Dark', 'Ossuary of Good Company', 'Waxworks', 'Snuffed Chapel'],
  3: ['Works That Never Stopped', 'Red-Hot Cellar', 'Hammer and Tongs', 'Overtime Foundry', 'Slag Heap Below'],
  4: ['Snoring Cellar', 'Root Pantry', 'Turnip Vault', 'Hibernation Hall', 'Mossy Larder'],
  8: ['Archive of Everything Else', 'Hall of Filed Rooms', 'Index', 'Department of Lost Rooms', 'Pending Tray'],
}
/** n counts them all, and nth those of the same land. */
export const dungeonName = (n: number, region: number, nth: number) => { const own = BELOW[region] ?? DUNGEONS; return 'The ' + own[(BELOW[region] ? nth : n) % own.length] }

/** The castles of the patches, by the color that built them. No color has more than three. */
const CASTLES = [
  ['Castle Goodmorning', 'Fort Pardon', 'Bannerhall'],
  ['Castle Ebb', 'The Soggy Turret', 'Quillwater'],
  ['Castle Lament', 'The Crooked Crown', 'Fort Overdue'],
  ['Castle Kaboom', 'Fort Shortfuse', 'The Scorched Teapot'],
  ['Castle Acorn', 'Mosswick Tower', 'Fort Hedgehog'],
]
export const castleName = (color: number, n: number) => CASTLES[color][n % CASTLES[color].length]

/** The eight gates: five in the ring, from white to blue and on round to green, and three to the middle. */
export const PASSES = ['The Sentinels’ Gate', 'The Long Drawbridge', 'The Ribgate', 'The Broken Arch', 'The Lantern Hedge', 'The Cogwheel Door', 'The Tollhouse', 'The Humming Gate']
