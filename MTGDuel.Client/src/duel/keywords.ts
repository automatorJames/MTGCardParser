// What a card shows of its keywords beside its printed text (kept free of imports, so `npm test` can load it).

/** Power and toughness given, as a card prints them. */
export function buffLabel({ power, toughness }: { power: number; toughness: number }) {
  // (A nothing takes the other's sign, as cards print it: -2/-0, +5/+0.)
  const sign = (n: number, other: number) => (n < 0 || (n === 0 && other < 0) ? '-' : '+')
  return `${sign(power, toughness)}${Math.abs(power)}/${sign(toughness, power)}${Math.abs(toughness)}`
}

/** A keyword as cards print it: the engine calls some by one word ("FirstStrike", "ProtectionFromBlack"). */
export const spoken = (keyword: string) => keyword.replace(/(?<=[a-z])[A-Z]/g, c => ` ${c.toLowerCase()}`)

/** The live keywords the printed text has no line for ("Flying", "Ward {2}", "Flying, vigilance" are lines of their own). */
export function gainedKeywords(named: string[] | undefined, oracleText: string | undefined, zone: string) {
  // (The engine names the kind as well as the whole of it: "Protection" beside "Protection from red".)
  const all = named?.map(spoken), keywords = all?.filter(k => !all.some(o => o.startsWith(`${k} `)))
  // Without printed text (a token, a card the catalog lacks) the text box lists the keywords already.
  if (!keywords?.length || oracleText == null || zone !== 'Battlefield') return []
  const lines = oracleText.toLowerCase().split('\n').map((l) => l.replace(/\(.*?\)/g, '').trim())
  const printed = (k: string) => {
    const kw = k.toLowerCase()
    return lines.some((l) => l.startsWith(kw) || l.split(/[,;]/).some((part) => part.trim().startsWith(kw)))
  }
  return keywords.filter((k) => !printed(k) && !offBattlefield(k))
}

/**
 * Keywords that only work from another zone (cycling from the hand, flashback from the graveyard): nothing to mark on a
 * permanent. The engine names them as kinds ("Typecycling" for Forestcycling), so the printed line doesn't match them.
 */
const OFF_BATTLEFIELD = new Set([
  'cycling', 'typecycling', 'landcycling', 'basic landcycling', 'flashback', 'madness', 'ninjutsu', 'commander ninjutsu', 'evoke',
  'kicker', 'multikicker', 'buyback', 'entwine', 'escape', 'unearth', 'embalm', 'eternalize', 'encore', 'retrace', 'jump-start',
  'aftermath', 'disturb', 'blitz', 'dash', 'prowl', 'spectacle', 'surge', 'emerge', 'foretell', 'plot', 'mutate', 'morph',
  'megamorph', 'disguise', 'suspend', 'transmute', 'channel', 'scavenge', 'bestow', 'overload', 'replicate', 'splice', 'cleave',
  'casualty', 'conspire', 'offering', 'awaken', 'squad', 'craft', 'harmonize', 'mayhem', 'warp', 'sneak', 'web-slinging',
  'freerunning', 'impending', 'miracle', 'recover', 'forecast', 'reinforce', 'bloodrush', 'dredge', 'transfigure',
])

function offBattlefield(keyword: string) {
  const kw = keyword.toLowerCase()
  return [...OFF_BATTLEFIELD].some((k) => kw === k || kw.startsWith(`${k} `))
}
