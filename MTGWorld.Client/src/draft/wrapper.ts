import { colors, clamp, text, weave, wide } from '../art/swag/kit.ts'
import { hex, lit, mix, Pixels, type RGB } from '../art/pixels.ts'
import { hash2 } from '../world/rng.ts'

// The wrapper of a pack, painted for its set: two colors, a sign, and one of its paintings. And how it looks while it is
// being torn open.

export const PACK_W = 96, PACK_H = 150
/** How much there is about it on the picture of a pack being torn: for the strip to curl up and fly off into. */
export const ROOM = { x: 34, y: 46 }

/** from says which part of a painting too wide for the pack is seen, from 0, its left, to 1. */
interface Dress { colors: string; card: string; emblem: string[]; from?: number }
const e = (s: string) => s.split('/')

/** By a set's code: its color and what trims it, the card whose painting is on it, and its sign. */
export const PACKS: Record<string, Dress> = {
  lea: { colors: '2f3a86 e6b84e', card: 'Shivan Dragon', from: 1, emblem: e('....#..../...###.../...#.#.../..##.##../..#...#../.#######./.#.....#./##.....##/#.......#') },
  arn: { colors: '9a5f1c ffe39a', card: 'Juz\u00e1m Djinn', emblem: e('......##./.......##/.......##/......###/#....###./##..###../.######../..####.../.##......') },
  atq: { colors: '6d4a2a e3b071', card: 'Colossus of Sardia', emblem: e('........./#########/.#######./...####../....##.../....##.../...####../.#######./.#######.') },
  leg: { colors: '2c6245 f0d47c', card: 'Nicol Bolas', emblem: e('#########/.#######./..#.#.#../..#.#.#../..#.#.#../..#.#.#../..#.#.#../.#######./#########') },
  drk: { colors: '2b2438 c49ad8', card: 'Frankenstein\'s Monster', emblem: e('...####../.###...../.##....../##......./##......./##......./.##....../.###...../...####..') },
  fem: { colors: '6a2f2c e0b85c', card: 'Hymn to Tourach', emblem: e('........./#...#...#/#...#...#/##.###.##/#########/#########/#########/........./#########') },
  ice: { colors: '2b6f98 ecfaff', card: 'Jester\'s Cap', emblem: e('....#..../.#..#..#./..#.#.#../...###.../#########/...###.../..#.#.#../.#..#..#./....#....') },
  hml: { colors: '7d3b2a f2c088', card: 'Baron Sengir', emblem: e('..#####../.##.#.##./##..#..##/#...#...#/#########/#...#...#/##..#..##/.##.#.##./..#####..') },
  all: { colors: '35564f d9e6c0', card: 'Force of Will', emblem: e('##......./######.../#########/#######../####...../##......./##......./##......./##.......') },
  mir: { colors: 'b0671f ffe7a0', card: 'Zuberi, Golden Feather', emblem: e('..##.##../.#######./##.###.##/#...#...#/....#..../....#..../...##..../...##..../.######..') },
  vis: { colors: '8a3f5c ffd2b0', card: 'Vampiric Tutor', emblem: e('#########/##.....##/.##...##./.##...##./..##.##../..##.##../...###.../...###.../....#....') },
  wth: { colors: '4b5a78 ffd98a', card: 'Gemstone Mine', emblem: e('........./###...###/####.####/#...#...#/#...#...#/#...#...#/####.####/.###.###./....#....') },
  tmp: { colors: '4a2a6a f0a0ff', card: 'Commander Greven il-Vec', emblem: e('..####.../.######../########./#########/....##.../...##..../..#####../....##.../...##....') },
  sth: { colors: '3a3a44 ff9a5a', card: 'Sliver Queen', emblem: e('#.#.#.#.#/#########/#.#.#.#.#/#.#.#.#.#/#########/#.#.#.#.#/#.#.#.#.#/#########/#.#.#.#.#') },
  exo: { colors: '1f5f6b c0ffe0', card: 'Survival of the Fittest', emblem: e('........./..#####../.#.....#./#.......#/#########/#########/.#.#.#.#./.#.#.#.#./.#.#.#.#.') },
  usg: { colors: '7a6428 fff0b0', card: 'Morphling', emblem: e('...#.#.../.#######./.##...##./##.....##/.#.....#./##.....##/.##...##./.#######./...#.#...') },
  ulg: { colors: '3f5a2c e8ffa8', card: 'Palinchron', emblem: e('.#######./#########/#########/.#######./....#..../....#..../....#..../....#..../...###...') },
  uds: { colors: '5a2a3a ffc0d0', card: 'Masticore', emblem: e('...###.../....#..../....#..../...#.#.../..#...#../..#####../.#######./#########/.#######.') },
  mmq: { colors: '1f4a7a ffcf6a', card: 'Two-Headed Dragon', emblem: e('#########/#########/#..###..#/#..###..#/#########/.###.###./.##...##./..#####../...###...') },
  nem: { colors: '4a1f24 ff8a7a', card: 'Ascendant Evincar', emblem: e('.##...##./###.#.###/#########/#########/###.#.###/.##.#.##./....#..../....#..../....#....') },
  pcy: { colors: '2a5a8a d0f0ff', card: 'Avatar of Woe', emblem: e('....#..../...###.../..##.##../.##...##./##..#..##/.##...##./..##.##../...###.../....#....') },
  inv: { colors: '6a2a7a ffd070', card: 'Crosis, the Purger', emblem: e('..#####../.##.#.##./##..#..##/#...#...#/#########/#..###..#/##.###.##/.##.#.##./..#####..') },
  pls: { colors: '2a6a5a ffb0e0', card: 'Flametongue Kavu', emblem: e('####...../#..#...../#..#####./####...#./..#....#./..#...###/..#####.#/......#.#/......###') },
  apc: { colors: '20202c ff6a4a', card: 'Spiritmonger', emblem: e('....#..../.#..#..#./..#.#.#../...###.../..#####../.#######./.##.#.##./.#######./..#.#.#..') },
  ody: { colors: '8a6a3a f8f0d0', card: 'Psychatog', emblem: e('..#####../.#.....#./#..###..#/#.#...#.#/#.#.#.#.#/#.#..##.#/#..#...#./.#..###../..#......') },
  tor: { colors: '241a30 a0ff9a', card: 'Laquatus\'s Champion', emblem: e('.#.....#./##.....##/##.....##/.##...##./..##.##../...###.../..##.##../.##...##./##.....##') },
  jud: { colors: 'c0a860 5a2a1a', card: 'Phantom Centaur', emblem: e('....#..../#########/#...#...#/#...#...#/##..#..##/##..#..##/....#..../...###.../..#####..') },
  ons: { colors: '5a3a1c ffb84a', card: 'Silvos, Rogue Elemental', emblem: e('#.......#/##.....##/.##...##./..##.##../...###.../..##.##../.##...##./####.####/.##...##.') },
  lgn: { colors: '8a2a2a ffe8c8', card: 'Akroma, Angel of Wrath', emblem: e('#...#...#/##.###.##/#########/###.#.###/.#######./..#####../...###.../...###.../....#....') },
  scg: { colors: '3a4a1c f0ff70', card: 'Siege-Gang Commander', emblem: e('......###/.....####/....###../...###..#/..#####.#/.########/.##...##./##......./#........') },
  mrd: { colors: '6a7a70 f4f0c8', card: 'Platinum Angel', from: 0.25, emblem: e('##......./.###...../..####.../...####../....####./.....###./......#.#/.....#.#./.......##') },
  dst: { colors: '1c2c3a b8dcf4', card: 'Darksteel Colossus', emblem: e('..#####../.#.###.#./##.###.##/##.###.##/.#.###.#./#.#.#.#.#/.#.#.#.#./..##.##../....#....') },
  '5dn': { colors: 'b8432a ffe27a', card: 'Eternal Witness', emblem: e('....#..../#...#...#/##.###.##/.#######./.###.###./.##...##./.##...##./.##...##./###...###') },
  chk: { colors: '8a2430 f6dca0', card: 'Meloku the Clouded Mirror', emblem: e('#.......#/#########/.#######./..#.#.#../.#######./..#.#.#../..#...#../..#...#../.##...##.') },
  bok: { colors: '26325e ffb096', card: 'Ninja of the Deep Hours', from: 0.9, emblem: e('......#../.....##../####.##../.######../...###.../..######./..##.####/..##...../..#......') },
  sok: { colors: '3c6a78 ffdca0', card: "Kataki, War's Wage", emblem: e('....#..../...###.../..#####../.#######./#########/.#..#..#./.#######./.#..#..#./#########') },
  rav: { colors: '4a5260 f0c878', card: 'Watchwolf', emblem: e('....#..../....#..../...###.../...###.../#.#####.#/#.##.##.#/#########/#########/#########') },
  gpt: { colors: '3b2f8f ff9f6a', card: 'Niv-Mizzet, the Firemind', from: 0.15, emblem: e('....#..../.#######./.#.###.#./....#..../...###.../.###.###./#.#####.#/####.####/#..#.#..#') },
  dis: { colors: '14584e ffc04a', card: 'Rakdos the Defiler', emblem: e('##.....##/###...###/.###.###./..#...#../...#.#.../..#####../....#..../...###.../....#....') },
  csp: { colors: '8fb4cc 16304a', card: 'Haakon, Stromgald Scourge', emblem: e('...######/####....#/#.##..#.#/#.##..###/.###.#.##/.#.#.#..#/...###.../....#..../....#....') },
  tsp: { colors: '56603a f0e2b0', card: 'Teferi, Mage of Zhalfir', from: 0.75, emblem: e('#########/.#.....#./.#######./..#####../...###.../..#.#.#../.#..#..#./.#.###.#./#########') },
  plc: { colors: '6e2410 ffc05a', card: 'Akroma, Angel of Fury', emblem: e('...#####./..#######/..#....##/.######.#/###...###/#.######./##....#../#######../.#####...') },
  fut: { colors: '1c4450 c8f48a', card: 'Tarmogoyf', from: 0.35, emblem: e('........./..#####../.#######./##.#.#.##/.#.#.#.#./##.#.#.##/.#######./..#####../.........') },
  lrw: { colors: '4f7a2a ffe9a0', card: 'Doran, the Siege Tower', emblem: e('.....##../....###../..#####../.####.##./.###.###./.##.#####/.#.#####./..#####../##.......') },
  mor: { colors: 'a8526a fff0c0', card: 'Vendilion Clique', emblem: e('....##.../.#...###./##..###../##.###..#/##.....##/.#.###.##/#.#####.#/#.#####.#/.#.###.#.') },
  shm: { colors: '1e3a34 d8e85a', card: 'Oona, Queen of the Fae', from: 0.8, emblem: e('........./####...../.#####.##/..#####../..#######/..#.###.#/.....#.#./........./.........') },
  eve: { colors: '4a3a6e ffc890', card: 'Figure of Destiny', emblem: e('........./..#...#../..##.##../#.#####.#/##.###.##/##.....##/...###.../...###.../....#....') },
  ala: { colors: '24503a fff0d8', card: 'Mayael the Anima', emblem: e('....#..../..#.#.#../..#.#.#../#.#.#.#.#/#.#.#.#.#/#.#.#.#.#/..#.#.#../..#.#.#../....#....') },
  con: { colors: '6e2212 ffc468', card: 'Malfegor', emblem: e('....#..../...###.../#.#.#.#.#/#.#.#.#.#/.##.#.##./.##.#.##./..#.#.#../...###.../....#....') },
  arb: { colors: '74407a ffdc90', card: 'Bloodbraid Elf', from: 0.8, emblem: e('...###.../.#.###.#./#.#.#.#.#/#.#.#.#.#/#########/#.#.#.#.#/#.#.#.#.#/.#.###.#./...###...') },
  m10: { colors: 'a8842e fff4d0', card: 'Baneslayer Angel', from: 0.65, emblem: e('.#######./........./#.#.#.###/###.#.#.#/###.#.###/#.#....../#.#....../........./.#######.') },
  zen: { colors: '2c6670 f2cf8a', card: 'Lotus Cobra', emblem: e('....#..../..#####../#########/..#####../#...#...#/###...###/.#######./..#####../....#....') },
  wwk: { colors: '54303c f8b45c', card: 'Stoneforge Mystic', emblem: e('....#..../..##.##../####.####/#.......#/.###.###./.###.###./..##.##../..##.##../....#....') },
  roe: { colors: '43345e f0b8b0', card: 'Emrakul, the Aeons Torn', emblem: e('...#.#.../..##.##../..##.##../.#.#.#.#./##.#.#.##/.#.#.#.#./..##.##../..##.##../...#.#...') },
  m11: { colors: '54589a ffe6a8', card: 'Sun Titan', emblem: e('.#######./........./#...#.#.#/##.##.#.#/#.#.#.#.#/#...#..../#...#..../........./.#######.') },
  som: { colors: '5a4e34 d4ee6c', card: 'Wurmcoil Engine', from: 0.7, emblem: e('..#####../.#.....#./#..###..#/#.#####.#/#.##..#.#/#.##..#.#/#..#....#/.#.....#./..#####..') },
  mbs: { colors: '6e4012 ffe4a0', card: 'Hero of Bladehold', from: 0.35, emblem: e('....#..../.#..#..#./##..#..##/###.#.###/##.#.#.##/##.#.#.##/.###.###./..#####../....#....') },
  nph: { colors: '38302f f4e8dc', card: 'Elesh Norn, Grand Cenobite', emblem: e('....#..../....#..../..#####../.##.#.##./.#..#..#./.##.#.##./..#####../....#..../....#....') },
  m12: { colors: '8e3a1c d8f2f4', card: 'Phantasmal Dragon', from: 0.65, emblem: e('.#######./........./#.#.#.##./###.#...#/###.#..#./#.#...###/#.#....../........./.#######.') },
  isd: { colors: '3a3450 e8a860', card: 'Olivia Voldaren', emblem: e('...###.../.##.#.##./###.#.###/#.#.#.#.#/..#.#.#../..#####../..#####../.#######./#...#...#') },
  dka: { colors: '1e2c3a d8c070', card: 'Mikaeus, the Unhallowed', emblem: e('...#.#.../..##.##../.##.#.##./#########/.#######./.##.#.##./..#.#.#../..#.#.#../....#....') },
  avr: { colors: 'c8b88a 3a2c50', card: 'Avacyn, Angel of Hope', emblem: e('###...###/####.####/#.##.##.#/.###.###./.##...##./.##...##./..#####../....#..../....#....') },
  m13: { colors: '5c2f22 cfe59a', card: 'Thragtusk', emblem: e('.#######./........./#.#.#.###/###.#...#/###.#..##/#.#.#...#/#.#...###/........./.#######.') },
  rtr: { colors: '6a5a1e f4ffc0', card: "Trostani, Selesnya's Voice", emblem: e('...#.#.../..##.##../.###.###./####.####/###...###/.##...##./.##...##./.#######./.#######.') },
  gtc: { colors: '34505a a8f0e0', card: 'Prime Speaker Zegana', emblem: e('........./....#..../...###.../..##.##../.#.#.#.#./##.#.#.##/###...###/##.....##/.........') },
  dgm: { colors: '5e1a3e ffc45a', card: 'Blood Baron of Vizkopa', emblem: e('....#..../..##.##../...#.#.../.#.#.#.#./##.#.#.##/#.##.##.#/#.#...#.#/#.#...#.#/#.#####.#') },
  m14: { colors: '3e5680 ffc890', card: 'Kalonian Hydra', emblem: e('.#######./........./#.#.#.#.#/###.#.#.#/###.#.###/#.#.#...#/#.#....../........./.#######.') },
  ths: { colors: '23456e f0c890', card: 'Thassa, God of the Sea', emblem: e('...###.../.#..#..#./##..#..##/##..#..##/##..#..##/.#..#..#./.#######./..#####../.#######.') },
  bng: { colors: '1f4a40 ffb46a', card: 'Xenagos, God of Revels', emblem: e('...#.#.../...#.#.../##.#.#.##/.###.###./.##...##./.##...##./.###.###./.#######./..#####..') },
  jou: { colors: '3c2860 e8d4ff', card: 'Keranos, God of Storms', from: 0.38, emblem: e('...###.../..#.#.#../#.#.#.#.#/###.#.###/##..#..##/##..#..##/#########/.#######./..#####..') },
  m15: { colors: '6a3a22 f4d890', card: 'Goblin Rabblemaster', emblem: e('.#######./........./#.#.#.###/###.#.#../###.#.##./#.#.#...#/#.#...##./........./.#######.') },
  ktk: { colors: 'b0783a 3a2014', card: 'Siege Rhino', from: 0.65, emblem: e('....#..../#..###..#/.#.###.#./#.#.#.#.#/.#.#.#.#./.#..#..#./...#.#.../..#.#.#../.#..#..#.') },
  frf: { colors: '1c3a44 e8d08a', card: 'Tasigur, the Golden Fang', from: 0.55, emblem: e('....#..../....##.../.###.#..#/####.####/#####.###/#..##.##./....#..../....#..../....#....') },
  dtk: { colors: '43307e ffb48a', card: 'Thunderbreak Regent', emblem: e('....#..../#..###..#/#########/.#.###.#./.##.#.##./..#####../.#.###.#./.##.#.##./.#..#..#.') },
  ori: { colors: '2c4a78 f2dca8', card: "Jace, Vryn's Prodigy // Jace, Telepath Unbound", emblem: e('..#####../.#######./####.####/##.#.#.##/##.#.#.##/#..#.#..#/#.......#/#.......#/.........') },
  bfz: { colors: '5c3a5e ffc49a', card: 'Ulamog, the Ceaseless Hunger', from: 0.8, emblem: e('....#..../...###.../.#######./####.####/##..#..##/#..##.#../.###.###./..#####../....#....') },
  ogw: { colors: '3d5570 ffdf9e', card: 'Linvala, the Preserver', from: 0.35, emblem: e('...#.#.../...#.#.../..##.##../.###.###./####.####/.###.###./..##.##../#..#.#..#/##.....##') },
  soi: { colors: '43202c ffab5c', card: 'Relentless Dead', emblem: e('..#####../.##...##./.#.....#./##.#.#.##/#.##.##.#/##.#.#.##/###...###/###...###/#.......#') },
  emn: { colors: '4e2f63 d6c8ee', card: 'Emrakul, the Promised End', emblem: e('....#..../..#####../.#######./..##.##../##.#.#.##/#.##.##.#/.###.###./...#.#.../.##...##.') },
  kld: { colors: '1f7480 ffd488', card: 'Torrential Gearhulk', from: 0.15, emblem: e('.###.###./##.#.#.##/#..#.#..#/#.##.##.#/#.#...#.#/#.##.##.#/##.....##/.#######./..#####..') },
  aer: { colors: 'a8482c a4ecf4', card: 'Kari Zev, Skyship Raider', emblem: e('.###.###./.#.#.#.#./..##.##../.#..#..#./#..###..#/#.##.##.#/#..#.#..#/##.#.#.##/.##...##.') },
  akh: { colors: 'e2c27a 1c5a6a', card: 'Hazoret the Fervent', emblem: e('....#..../...###.../..#.###../.#..####./...###.../##.....##/#.##.####/.##.####./...###...') },
  hou: { colors: '5a1612 86c8f0', card: 'The Scarab God', emblem: e('..#...#../..#...#../..##.##../.##...##./##.....##/##.....##/####.####/..#####../....#....') },
  xln: { colors: '1c6a4e ffd070', card: "Gishath, Sun's Avatar", from: 0.2, emblem: e('....#..../..#####../.#..#..#./.#.###.#./#########/.#.###.#./.#..#..#./..#####../....#....') },
  rix: { colors: '4a1a10 ffb83c', card: 'Rekindling Phoenix', emblem: e('...#.#.../...#.#.../...#.#.../...#.#.../..##.##../#.##.##.#/###.#.###/##.#.#.##/####.####') },
  dom: { colors: '7a2c3c ffc27c', card: 'Lyra Dawnbringer', emblem: e('..#####../.#######./.#######./#.##.##.#/##.###.##/#.#####.#/##.###.##/.##.#.##./..##.##..') },
  m19: { colors: '1e3c5c e8c468', card: 'Nicol Bolas, the Ravager // Nicol Bolas, the Arisen', from: 0.2, emblem: e('##.....##/###...###/##.#.#.##/##..#..##/........./..#..###./.##..#.#./..#..###./..#....#.') },
  grn: { colors: '3c1c6e ffb48c', card: 'Arclight Phoenix', from: 0.45, emblem: e('........./....#..../...###.../.#.#.#.#./.###.###./#########/#########/#.#####.#/#..###..#') },
  rna: { colors: 'a8201a ffe6c0', card: 'Judith, the Scourge Diva', emblem: e('........./#..###..#/#.#####.#/###...###/##.#.#.##/##.###.##/#...#...#/....#..../.........') },
  war: { colors: '2b3f7c ffb648', card: 'Feather, the Redeemed', emblem: e('....#..../..#.#.#../#.#.#.#.#/#.#.#.#.#/##.###.##/##..#..##/.##...##./..#####../....#....') },
  mh1: { colors: '2a5c8e ffc4d4', card: 'Urza, Lord High Artificer', emblem: e('........./..#...#../..##.##../..#####../#.#####.#/##.###.##/.##.#.##./..##.##../....#....') },
  m20: { colors: 'c25a1a fff0c0', card: 'Cavalier of Flame', from: 0.35, emblem: e('##.....##/###...###/##.#.#.##/##..#..##/........./.##..###./...#.#.#./..#..#.#./.###.###.') },
  eld: { colors: '5c3a5e ffe08a', card: 'Gilded Goose', emblem: e('....#..../..#.#.#../#.#####.#/##.....##/.#.#.#.#./##.#.#.##/...#.#.../...###.../....#....') },
  thb: { colors: '2e1f52 ffd070', card: 'Heliod, Sun-Crowned', from: 0.35, emblem: e('..#...#../.##...##./####.####/#########/.#..#..#./.#######./.##...##./..#####../...###...') },
  iko: { colors: '0f4a48 ffa858', card: 'Zirda, the Dawnwaker', emblem: e('......##./.....###./..#.####./..###..##/..##.#.##/.###.#.##/.##...##./########./.####....') },
  m21: { colors: '2a3450 ff8a5a', card: 'Terror of the Peaks', from: 0.65, emblem: e('##.....##/###...###/##.#.#.##/##..#..##/........./.##...#../...#.##../..#...#../.###..#..') },
  znr: { colors: '4a3f6b c8f06a', card: 'Omnath, Locus of Creation', emblem: e('.#..#..#./#..###..#/..#####../.##...##./.#.....#./.##...##./..##.##../#..###..#/.#..#..#.') },
  khm: { colors: '33406e e2c27a', card: 'Koma, Cosmos Serpent', emblem: e('.#.....#./##..#..##/###.#.###/#########/###.#.###/##..#..##/.#..#..#./....#..../...###...') },
  stx: { colors: '27407a ff9c6e', card: 'Galazeth Prismari', from: 0.6, emblem: e('#.......#/##.....##/###.#.###/.#######./.##.#.##./..#####../.#..#..#./...###.../....#....') },
  mh2: { colors: '35265e f2c46c', card: 'Ragavan, Nimble Pilferer', emblem: e('........./....#..../..####.#./.##...##./#.#.#.#.#/.##...##./.#.####../....#..../.........') },
  afr: { colors: '7c1d1a f0cf86', card: 'Tiamat', emblem: e('....#..../..##.##../##.#.#.##/#.......#/#..#..#.#/###..##.#/####..###/.###..##./...###...') },
  mid: { colors: '1f3a2e f0a64a', card: 'Adeline, Resplendent Cathar', emblem: e('...###.../.##...##./.#...#.#./#...###.#/#..###..#/.#####..#/######..#/.####..#./..#.###..') },
  vow: { colors: '5c0d22 ecc4b4', card: 'Anje, Maid of Dishonor', emblem: e('........./.#.....#./.#.#.#.#./#########/#########/.##.#.##./.#..#..#./...###.../....#....') },
  neo: { colors: '3a1658 5cf0e6', card: 'Satoru Umezawa', emblem: e('......##./...#.####/..###.###/..#.##.##/.##.#.##./.#.#.#.#./##.##..##/#...#...#/.........') },
  snc: { colors: '1f2733 e8bf58', card: 'Jetmir, Nexus of Revels', emblem: e('#.......#/##.###.##/#.#.#.#.#/#########/.#.###.#./#.#####.#/.#.###.#./..#...#../.........') },
  dmu: { colors: '3e3a5c f4a860', card: 'Sheoldred, the Apocalypse', emblem: e('..#.#.#../.##.#.##./.#.###.#./##.###.##/###...###/#..#.#..#/.###.###./..##.##../...#.#...') },
  bro: { colors: '2e3f4e f08a4a', card: 'Urza, Prince of Kroog', emblem: e('...###.../..######./.#.####../###...###/###.#.###/###...###/..####.#./.######../...###...') },
  one: { colors: 'e8e0dc 8a1f2c', card: 'Atraxa, Grand Unifier', emblem: e('..##.##../.###.###./###...###/##.#.#.##/##.#.#.##/##.#.#.##/###...###/.###.###./..##.##..') },
  mom: { colors: '8a1e4a 9ee8cc', card: 'Ghalta and Mavren', from: 0.75, emblem: e('#..###.../.#....##./..#.#..##/#..#....#/#.#.##..#/#...###../.#...###./.##...###/...##..##') },
  ltr: { colors: '2a2118 f2b53a', card: 'The One Ring', emblem: e('...###.../.#######./##.#.#.##/#########/#.#####.#/##.....##/.#######./.##.#.##./...###...') },
  woe: { colors: '1e2c52 bfe0ff', card: 'Talion, the Kindly Lord', emblem: e('........./.##...##./###.#.###/##.###.##/###.#.###/###...###/####.####/#..#.#..#/####.####') },
  lci: { colors: '4a2c5e f0c060', card: 'Bonehoard Dracosaur', from: 0.65, emblem: e('....#..../.#.###.#./.##...##./..#.#.#../##.###.##/..#.#.#../.##...##./.#.###.#./....#....') },
  mkm: { colors: '3a2a1e a8d8f4', card: 'Alquist Proft, Master Sleuth', emblem: e('##......./###....../.###...##/..###.##./...####../....#.#../...####../..##..##./..#....##') },
  otj: { colors: 'd88c6a 2e2350', card: 'Bonny Pall, Clearcutter', emblem: e('........./...###.../..#...#../##.###.##/.##.#.##./..##.##../...###.../....#..../.........') },
  mh3: { colors: '4a2452 ffb45c', card: "Phlage, Titan of Fire's Fury", emblem: e('........./..#####../.#######./.##...##./#.#...#.#/##.#.#.##/.#.#.#.#./........./.........') },
  blb: { colors: '3f5a2a f0a848', card: 'Mabel, Heir to Cragflame', emblem: e('....#..../#..###..#/##.###.##/#########/.###.###./####.####/..#####../....#..../....#....') },
  dsk: { colors: '1e2c34 e85a48', card: 'Valgavoth, Terror Eater', emblem: e('........./#.......#/###...###/##.#.#.##/.#..#..#./.#######./..##.##../..#...#../..#...#..') },
  fdn: { colors: 'e0cfa4 24406a', card: 'Loot, Exuberant Explorer', from: 0.2, emblem: e('....#..../...###.../...####../###.##.##/####.####/.##.#.##./.#.#####./.###.###./.##...##.') },
  dft: { colors: 'c8501e 1e2a3c', card: "Zahur, Glory's Past", from: 0.15, emblem: e('........./..#####../..###..##/.#..####./.#..##.../###....../###..##../#....##../.........') },
  tdm: { colors: '2e5a86 ffb8a4', card: 'Shiko, Paragon of the Way', from: 0.7, emblem: e('...#.##../#.######./###...##./######.##/##.###.##/##.######/.##...###/.######.#/..##.#...') },
  fin: { colors: '1f3f8f e6eef8', card: 'Traveling Chocobo', from: 0.3, emblem: e('.......#./##.##.###/#..#..#.#/##.##.#.#/#..#..#.#/#..#..#.#/#..#..#.#/......###/.......#.') },
  eoe: { colors: '1c1638 f08a6a', card: 'Quantum Riddler', emblem: e('....###../..##..##./.##...###/.#...###./##.###.#./#####.##./####.##../..####.../.........') },
  spm: { colors: 'b01e2a 9cc8ff', card: 'Taxi Driver', emblem: e('..#####../.#######./#.#####.#/#..###..#/#...#...#/##..#..##/#########/.#######./..#####..') },
  tla: { colors: '3a2a78 9ff0f4', card: 'Tiger-Seal', from: 0.6, emblem: e('..##.##../.###.###./.##...##./####.####/#########/#..###..#/.#..#..#./.#######./...###...') },
  ecl: { colors: '1f6f78 ffc2d6', card: 'Maralen, Fae Ascendant', from: 0.35, emblem: e('...##.#../..#..#.#./.....##.#/.##..###./###...###/###..###./.....##.#/..#..#.##/...##.#..') },
  tmt: { colors: '2e6a34 f08a2c', card: 'Transdimensional Bovine', from: 0.45, emblem: e('...#####./#.#######/#########/###.###.#/#.#..#..#/..#######/..##...##/...#####./....###..') },
  sos: { colors: '3b2a5e efe3c2', card: 'Silverquill, the Disputant', from: 0.4, emblem: e('..#####../##.###.##/###.#.###/#..###..#/#.#.#.#.#/#.#.#.#.#/.#..#..#./.##.#.##./....#....') },
  msh: { colors: 'b3202a f7e07c', card: 'Giant-Sized Flying Ant', from: 0.6, emblem: e('.....##../..###..#./#########/#.......#/#.#...#.#/#.##.##.#/#.#.#.#.#/#.#...#.#/#########') },
  hob: { colors: '2f5230 f6c64e', card: 'Smaug the Magnificent', from: 0.3, emblem: e('...###.../....#..../.##.#.##./##.###.##/#..#.#..#/##.###.##/.##.#.##./....#..../....#....') },
  fra: { colors: '3a2a66 8ef0dc', card: 'Liliana the Faultless', emblem: e('...###.../..#.###../.#..####./#..##.###/#.###...#/#.#.#.#.#/#.###...#/#..##..##/#########') },
}
const PLAIN: Dress = { colors: '4a4356 e0d0b0', card: '', emblem: e('.#######./##.....##/......##./.....##../....##.../....##.../........./....##.../....##...') }

const ink = hex('#17101f')
/** How far down the pack its edge is torn, at a column of it. */
const torn = (x: number) => 13 + Math.floor(hash2(x >> 1, 3, 77) * 3) + (x & 1)

/** How many cards a pack of a set has, where it isn't the usual fifteen (MTGWorld.Server/Calendar/sheets.json). */
const FEWER: Record<string, number> = { arn: 8, atq: 8, drk: 8, fem: 8, hml: 8, all: 12 }
for (const s of 'mkm otj mh3 blb dsk fdn dft tdm fin eoe spm tla ecl tmt sos msh hob fra'.split(' ')) FEWER[s] = 14
export const cardsIn = (set: string): number => FEWER[set] ?? 15

const kept = new Map<string, Promise<HTMLCanvasElement>>()
/** A pack's picture, painted once. art is where its painting is, if it is known. */
export function wrapper(set: string, name: string, art: string | null, cards = cardsIn(set)): Promise<HTMLCanvasElement> {
  const key = `${set}/${cards}/${art}`
  let p = kept.get(key)
  if (!p) kept.set(key, (p = paint(PACKS[set] ?? PLAIN, name, art, cards)))
  return p
}

async function paint(dress: Dress, name: string, art: string | null, cards: number): Promise<HTMLCanvasElement> {
  const p = new Pixels(PACK_W, PACK_H), [base, trim] = colors(dress.colors), W = PACK_W, H = PACK_H
  // Foil: a pillow lit from the left, with two broad creases of light across it.
  const foil = (x: number, y: number): RGB => {
    const u = x / (W - 1), round = 0.62 + 0.62 * Math.sin(Math.PI * clamp(u * 0.92 + 0.02)) - u * 0.16, gleam = Math.max(0, 1 - Math.abs(((x + y * 0.55) % 74) - 20) / 7) * 0.34
    const t = round + gleam + (weave(x, y) - 0.5) * 0.09
    return mix(lit(base, Math.min(t, 1.35)), trim, gleam * 0.35)
  }
  p.rect(0, 0, W, H, foil)
  for (const y0 of [0, H - 9]) p.rect(0, y0, W, 9, (x, y) => lit(foil(x, y), x % 3 === 0 ? 0.68 : x % 3 === 1 ? 1.12 : 0.95))
  p.rect(0, 9, W, 1, lit(base, 0.5)); p.rect(0, H - 10, W, 1, lit(base, 0.5))
  // Its teeth.
  for (let x = 0; x < W; x += 4) for (const y of [0, H - 1]) for (const d of [0, 3]) p.data[(y * W + x + d) * 4 + 3] = 0
  // The name, in one line or two, as large as it will go.
  const plain = name.toUpperCase().replace(/[^A-Z0-9 .,!?'-]/g, ''), words = plain.split(' ').filter(Boolean)
  const lines = wide(plain.replace(/ /g, '.'), 2) <= 84 || words.length < 2 ? [plain] : [words.slice(0, Math.ceil(words.length / 2)).join(' '), words.slice(Math.ceil(words.length / 2)).join(' ')]
  const say = (s: string, y: number, k: number, f: RGB) => {
    const parts = s.split(' '), gap = 3 * k, all = parts.reduce((n, w) => n + wide(w, k), 0) + gap * (parts.length - 1)
    let x = Math.round((W - all) / 2)
    for (const w of parts) { text(p, w, x + 1, y + 1, ink, k); text(p, w, x, y, f, k); x += wide(w, k) + gap }
  }
  const k = Math.max(...lines.map(l => wide(l.replace(/ /g, '.'), 2))) <= 92 ? 2 : 1, tall = lines.length * 5 * k + (lines.length - 1) * 3
  lines.forEach((l, i) => say(l, Math.round((lines.length > 1 ? 26 : 29) - tall / 2) + i * (5 * k + 3), k, trim))
  const top = 43, high = 58
  p.rect(5, top - 2, W - 10, high + 4, trim); p.rect(6, top - 1, W - 12, high + 2, ink)
  // The sign, on a disc.
  const cy = top + high + 17
  p.ellipse(W / 2, cy, 13.5, 13.5, trim); p.ellipse(W / 2, cy, 12.5, 12.5, ink); p.ellipse(W / 2, cy, 11.5, 11.5, lit(base, 0.7))
  dress.emblem.forEach((row, j) => [...row].forEach((c, i) => { if (c === '#') p.rect(W / 2 - 9 + i * 2, cy - 9 + j * 2, 2, 2, (_, y) => (y < cy ? lit(trim, 1.1) : trim)) }))
  say(`${cards} CARDS`, H - 17, 1, trim)
  const canvas = p.canvas(), g = canvas.getContext('2d')!
  if (art) {
    const img = new Image()
    img.src = art
    try { await img.decode(); g.imageSmoothingEnabled = false; const w = W - 14, sx = Math.round((img.width - w) * (dress.from ?? 0.5)), sy = Math.round((img.height - high) * 0.35); g.drawImage(img, sx, sy, w, high, 7, top, w, high) } catch { /* It does without a painting. */ }
    // The foil's gleam goes over the painting too.
    g.fillStyle = '#fff'
    for (let y = top; y < top + high; y++) for (let x = 7; x < W - 7; x++) { const v = Math.max(0, 1 - Math.abs(((x + y * 0.55) % 74) - 20) / 7); if (v > weave(x, y) * 1.2) { g.globalAlpha = 0.2; g.fillRect(x, y, 1, 1) } }
    g.globalAlpha = 1
  }
  return canvas
}

/** Draws a pack that is torn so far across, from 0 to 1, from the left (1) or the right (-1); and once it is, how far off strip and wrapper are, from 0 to 1. */
export function drawPack(g: CanvasRenderingContext2D, pack: HTMLCanvasElement, open: number, way: 1 | -1, off: number) {
  const { x: rx, y: ry } = ROOM, far = open * PACK_W
  g.setTransform(1, 0, 0, 1, 0, 0)
  g.clearRect(0, 0, g.canvas.width, g.canvas.height)
  g.imageSmoothingEnabled = false
  if (off < 1) {
    // What is inside looks out where it is open: the edges of the cards, and light.
    for (let x = 2; x < PACK_W - 2; x++) {
      const d = far - (way > 0 ? x : PACK_W - 1 - x)
      if (d <= 0) continue
      const peep = Math.min(5, d * 0.4) * (1 - off)
      g.fillStyle = x % 5 === 2 ? '#8a6038' : '#5b3a1e'
      g.fillRect(rx + x, ry + torn(x) - peep, 1, peep + 1)
      const glow = Math.round(Math.min(16, d * 0.5) * (0.75 + 0.25 * Math.sin(x * 1.7)))
      for (let i = 0; i < glow; i++) { g.fillStyle = `rgba(255, 226, 150, ${0.75 * (1 - off) * (1 - i / glow) ** 1.6})`; g.fillRect(rx + x, Math.round(ry + torn(x) - peep) - i - 1, 1, 1) }
    }
    g.globalAlpha = 1 - off
    const sink = Math.round(off * off * 60)
    for (let x = 0; x < PACK_W; x++) { const y = torn(x); g.drawImage(pack, x, y, 1, PACK_H - y, rx + x, ry + y + sink, 1, PACK_H - y) }
    // A pale edge along the tear.
    g.fillStyle = '#fff'
    for (let x = 0; x < PACK_W; x++) if (far > (way > 0 ? x : PACK_W - 1 - x)) g.fillRect(rx + x, ry + torn(x) + sink, 1, 1)
    // The strip: what is torn curls up and back, the more the longer ago.
    if (off > 0) g.setTransform(1, 0, 0, 1, way * off * 50, -off * 40)
    for (let x = 0; x < PACK_W; x++) {
      const d = Math.max(0, far - (way > 0 ? x : PACK_W - 1 - x)), up = Math.min(30, d * 0.12 + d * d * 0.0042), y = torn(x)
      g.drawImage(pack, x, 0, 1, y, Math.round(rx + x + way * up * 0.35), Math.round(ry - up), 1, y)
    }
    g.globalAlpha = 1
  }
}
