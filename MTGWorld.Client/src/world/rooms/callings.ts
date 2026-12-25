// What the smith of each land is in the middle of, and what each land's elder keeps by the desk, in the order of the lands (looks in art/stores/callings.ts).

interface Kept { name: string; verb?: string; tall: number; lines: string[] }

export const WORK: readonly Kept[] = [
  { name: 'Cat in Plate', tall: 1.6, lines: ['Full plate, for a cat. The cat has been told to hold still. The cat is considering it.', '\u201cSIR BISCUIT. THIRD FITTING.\u201d'] },
  { name: 'Diving Helmet', tall: 1.5, lines: ['It\u2019s for a fish, to go out in. He\u2019s breaking it in.', 'It keeps the water in, and the draft out.'] },
  { name: 'Cage', tall: 1.6, lines: ['Made to order. The customer says that it\u2019s lovely, and drifts out by the front.', '\u201cGUARANTEED TO HOLD ANYTHING.\u201d Somebody has written \u201cnearly.\u201d'] },
  { name: 'Cannon', tall: 1.3, lines: ['\u201cHow does it look in there?\u201d \u201cDark!\u201d says the cannon.', 'You pull at a boot. It says \u201cother one.\u201d'] },
  { name: 'Snail', tall: 1.2, lines: ['He\u2019s being shod. It isn\u2019t the shoes. It\u2019s that horses get them.', 'He\u2019ll be ready by Friday. So will he.'] },
  { name: 'Weathercock', tall: 1.9, lines: ['He\u2019s in for his nerves. He\u2019s seen the weather.', '\u201cNorth,\u201d he says. \u201cSouth. NORTH.\u201d You step back a little.'] },
  { name: 'Rocking Camel', tall: 1.5, lines: ['Tin, for somebody small. It spits a little oil. They asked for that.', 'You give it a push. It gives you a look.'] },
  { name: 'Helper', tall: 1.4, lines: ['The smith\u2019s new help, as far as it\u2019s done. The head has views already.', '\u201cHIGHER,\u201d says the head. The arm ignores it.'] },
  { name: 'Magnet', tall: 1.7, lines: ['Somebody left it on. The inn would like its spoons back.', 'Your belt buckle leans in. So do you.'] },
]
export const KEPT: readonly Kept[] = [
  { name: 'Owl', tall: 1.9, lines: ['It has read everything twice, and it didn\u2019t care for the ending.', '\u201cWhom,\u201d says the owl.'] },
  { name: 'Goldfish', tall: 1.6, lines: ['The elder asks it everything. It says \u201cblub,\u201d and they do that.', 'It wore the glasses first. The elder copied.'] },
  { name: 'Crystal Ball', tall: 1.6, lines: ['You look into the future. The future blinks.', 'It\u2019s very good on yesterday.'] },
  { name: 'Small Volcano', tall: 1.7, lines: ['It\u2019s let out twice a day. The little houses are insured.', 'You hold your hand over it. That\u2019s your sleeve seen to.'] },
  { name: 'Sapling', tall: 1.9, lines: ['It\u2019s older than the elder, and waters itself, and has asked not to be moved.', '\u201cHoom,\u201d it says. Nobody knows where it picked that up.'] },
  { name: 'Jar of Storm', tall: 1.7, lines: ['A small one, kept for a dull day. The house in it isn\u2019t anybody\u2019s now.', '\u201cDO NOT SHAKE.\u201d You weren\u2019t going to. Now you want to.'] },
  { name: 'Hourglass', tall: 1.8, lines: ['It says how long it is until lunch. It\u2019s always until lunch.', 'The lizard turns it over. It\u2019s a position of trust.'] },
  { name: 'Clockwork Heavens', tall: 1.6, lines: ['The sun, four moons, and a spring that nobody can account for.', 'It\u2019s nine minutes fast. So, therefore, is everything.'] },
  { name: 'Thing', tall: 1.5, lines: ['It was here before the house. They built the house round it, to have somewhere to look at it from.', 'The label says \u201c?\u201d and, smaller, \u201cdusts itself.\u201d'] },
]
