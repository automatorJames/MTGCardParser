// What the smith of each land is in the middle of, and what each land's elder keeps by the desk, in the order of the lands (looks in art/stores/callings.ts).

interface Kept { name: string; verb?: string; tall: number; lines: string[] }

export const WORK: readonly Kept[] = [
  { name: 'Cat in Plate', tall: 1.6, lines: ['The smith is making a suit of armor for a cat. The cat won\u2019t hold still.', 'A label on the armor says \u201cSIR BISCUIT, THIRD FITTING.\u201d'] },
  { name: 'Diving Helmet', tall: 1.5, lines: ['A diving helmet full of water, with a fish in it. The fish wears it to go for walks on land.', 'The helmet keeps the water in, so that the fish can breathe.'] },
  { name: 'Cage', tall: 1.6, lines: ['An iron cage, made for a ghost. The ghost has already floated out of it.', 'A label says \u201cHOLDS ANYTHING.\u201d Somebody has added \u201cALMOST.\u201d'] },
  { name: 'Cannon', tall: 1.3, lines: ['Somebody has climbed into the cannon to clean it, and now they\u2019re stuck.', 'You pull at the boots in the cannon. A voice inside says \u201cHarder!\u201d'] },
  { name: 'Snail', tall: 1.2, lines: ['The smith is fitting a snail with horseshoes. It only needs one.', 'The snail will be ready to go on Friday. It\u2019ll arrive some weeks later.'] },
  { name: 'Weathercock', tall: 1.9, lines: ['A metal rooster that shows which way the wind blows. It can\u2019t make up its mind.', '\u201cNorth!\u201d says the rooster. \u201cNo, south! No, north!\u201d'] },
  { name: 'Rocking Camel', tall: 1.5, lines: ['A tin camel that rocks, made for a child\u2019s birthday.', 'You give the tin camel a push. It rocks and squeaks.'] },
  { name: 'Helper', tall: 1.4, lines: ['The smith is building a metal helper. So far it has a head and one arm.', '\u201cHigher,\u201d says the metal head. The metal arm goes lower.'] },
  { name: 'Magnet', tall: 1.7, lines: ['The smith\u2019s magnet has pulled in all the spoons from the inn.', 'Your belt buckle pulls you toward the magnet.'] },
]
export const KEPT: readonly Kept[] = [
  { name: 'Owl', tall: 1.9, lines: ['The elder\u2019s owl has read every book in this room.', '\u201cWhom,\u201d says the owl. It likes good grammar.'] },
  { name: 'Goldfish', tall: 1.6, lines: ['The elder asks this goldfish for advice. It always says \u201cblub.\u201d', 'The goldfish is wearing tiny glasses, just like the elder\u2019s.'] },
  { name: 'Crystal Ball', tall: 1.6, lines: ['You look into the crystal ball. A big eye looks back at you.', 'The crystal ball shows you what happened yesterday.'] },
  { name: 'Small Volcano', tall: 1.7, lines: ['The elder keeps a tiny volcano on the table, with tiny houses around it.', 'The tiny volcano is hot enough to warm your hands on.'] },
  { name: 'Sapling', tall: 1.9, lines: ['This little tree waters itself with its own watering can.', '\u201cHoom,\u201d says the little tree.'] },
  { name: 'Jar of Storm', tall: 1.7, lines: ['There\u2019s a tiny storm in this jar, with real lightning.', 'A label on the jar says \u201cDO NOT SHAKE.\u201d'] },
  { name: 'Hourglass', tall: 1.8, lines: ['A lizard turns this hourglass over whenever the sand runs out.', 'The hourglass shows how long it is until lunch.'] },
  { name: 'Clockwork Heavens', tall: 1.6, lines: ['A clockwork model of the sky, with the sun and four moons.', 'The little moons go round the sun with a soft ticking sound.'] },
  { name: 'Thing', tall: 1.5, lines: ['Nobody knows what this thing is. It was here before the house was built.', 'The label on the strange thing only says \u201c?\u201d.'] },
]
