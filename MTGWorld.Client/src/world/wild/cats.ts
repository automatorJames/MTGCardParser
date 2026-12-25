import type { Site } from '../area.ts'

// Who the cats of the world are. There are always the same ones in the same places.

/** The coats a cat comes in: how each is painted is in art/looks/cats.ts. */
export const COATS = ['orange', 'black', 'gray', 'calico', 'tuxedo', 'cream', 'brown', 'white'] as const
export const TOWN_CATS = 2, ROAD_CATS = 14

const NAMES = [
  'Biscuit', 'Mulligan', 'Lord Fluffington', 'Sock', 'The Other Sock', 'Pudding', 'Mister Buttons', 'Turnip', 'Untap', 'Princess Mud', 'Gravel', 'Admiral Whiskers', 'Dumpling', 'Seven of Nine Lives', 'Bolt', 'Pickle',
  'Her Majesty', 'Crumb', 'Doctor Paws', 'Beans', 'Moss', 'Tax Collector', 'Noodle', 'Gerald', 'Old Tom', 'Young Tom', 'Tom, No Relation', 'Marmalade', 'Soup', 'Professor Naps', 'Button', 'Trample',
  'Mooch', 'Clementine', 'Shrimp', 'Baron von Purr', 'Oats', 'First Strike', 'Second Breakfast', 'Mittens', 'No Mittens', 'Waffle', 'Kevin', 'Duchess', 'Bandit', 'Potato', 'Little Potato', 'Vigilance',
  'Cinders', 'Mayor Tibbles', 'Bean Soup', 'Gus', 'Ghost', 'Nutmeg', 'Fog', 'Sir Leaps-a-Lot', 'Pebble', 'Stack', 'Damage on the Stack', 'Fern', 'Plum', 'Hugo', 'Midnight', 'Half Past Midnight',
  'Toast', 'Burnt Toast', 'Captain', 'Olive', 'Bramble', 'Sneeze', 'Gravy', 'Sunday', 'Bagel', 'Moth', 'Lentil', 'Agnes', 'Boots', 'Custard', 'Sprout', 'Widget', 'Thimble', 'Rumple', 'Nana', 'Zigzag',
]
/** What a cat has to say to being petted, the first time and after that. */
export const SAYS = [
  'Prrrrrt.', 'It leans on your hand until you’re holding up most of a cat.', 'It shows you its belly. It’s a trap. It’s always a trap.', 'It has decided that your boots are its boots.', 'It purrs like a very small cart on gravel.',
  'It pretends not to have noticed. It has noticed.', 'It headbutts your knee, for luck.', 'You’re covered in hair now. That’s how one knows one has been chosen.', 'It closes its eyes. You may go on.', 'Mrow.', 'It chirps at you as though you were a bird, or late.',
]
export const ASLEEP = ['One eye opens. It’s you. It closes again.', 'It goes on sleeping, but louder.', 'It stretches until it is twice as long, and folds back up.']
export const ENOUGH = 'That’s enough petting. It’ll let you know.'

export interface CatIs { key: string; name: string; coat: number; place: string }
/** The nth of the cats there are: names go round once before any is given twice, and then it is another by that name. */
const cat = (n: number, key: string, place: string): CatIs => { const at = (n * 37 + 11) % NAMES.length, again = Math.floor(n / NAMES.length); return { key, name: NAMES[at] + (again ? `, ${['also', 'again', 'another one'][Math.min(2, again - 1)]}` : ''), coat: (n * 5 + Math.floor(n / 8) * 3) % COATS.length, place } }

/** The cats of a town, by its number on the map. */
export const townCats = (town: Site): CatIs[] => Array.from({ length: 1 + (town.id % TOWN_CATS) }, (_, i) => cat(ROAD_CATS + town.id * TOWN_CATS + i, `town/${town.id}/${i}`, town.name))
export const roadCat = (n: number, by: Site): CatIs => cat(n, `road/${n}`, `the road by ${by.name}`)
/** The cat of a house, by the way to its door (Sim.where). They are all orange (render/insides), and all have a name of their own. */
export const houseCat = (where: string, place: string): CatIs => ({ ...cat([...where].reduce((h, c) => (Math.imul(h, 33) + c.charCodeAt(0)) >>> 0, 5381) % NAMES.length, `house/${where}`.slice(-64), place), coat: 0 })
