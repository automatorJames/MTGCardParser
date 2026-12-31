import type { Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { CAT, CHEST, FIRE } from './cottage.ts'
import { home, thing } from './homes.ts'
import { HOBBIES } from './hobbies.ts'
import type { Furnished, Furniture, Lamp } from './plan.ts'

// The cottages: whoever lives in one has filled it with what they do, so no two in a town are alike, nor any in a land. Walls, floors and what the pieces look like are in art/stores/dwellings.ts, by the same number. What is said here is meant to be plain to somebody who reads that line and no other.

interface Dwelling { who: string; size: [number, number]; stand: [number, number]; says: string[]; furniture: Furniture[]; lamps: Lamp[] }
type At = [number, number]
const it = (piece: string, at: At, on: Furniture['on'], name: string, from: At, reach: number, tall: number, lines: string[]): Furniture => thing(`home ${piece}`, at, on, name, from, reach, tall, lines)
const plain = (piece: string, at: At, on: Furniture['on'] = [0, 0, 0, 0]): Furniture => ({ piece: `home ${piece}`, at, on })
const hobby = (n: number, at: At, from: At): Furniture => thing(`hobby ${n}`, at, [Math.floor(at[0]), Math.floor(at[1]), Math.floor(at[0]), Math.floor(at[1])], HOBBIES[n].name, from, 1.7, HOBBIES[n].tall, HOBBIES[n].lines)

export const DWELLINGS: readonly Dwelling[] = [
  { who: 'Clockmaker', size: [11, 8], stand: [3, 3.3], lamps: [{ x: 5.5, y: 4, up: 2.2, strong: 9, color: 0xffd890 }],
    says: ['Welcome! I make clocks. Mind the wheel, the hamster is working.', 'If you want to know the time, ask me and not the clocks. They all disagree.', 'I sleep very well here. It\u2019s only when a clock stops that I wake up.'],
    furniture: [
      it('clock wall', [5.5, 1.3], [2, 1, 8, 1], 'Clocks', [5.5, 2.6], 1.7, 2.6, ['Ten clocks on one wall, and every one of them shows a different time.', 'You listen for a while. The ticking almost makes a tune.', 'The red clock is the only one that\u2019s right.']),
      it('clock bench', [3, 4.6], [2, 4, 3, 4], 'Workbench', [3, 5.7], 1.6, 1.5, ['A clock with its lid off. All the little wheels are turning.', 'Each tiny screw has a saucer of its own.']),
      hobby(5, [6.6, 4.3], [6.5, 5.6]), hobby(7, [8.6, 3.9], [8.6, 5.1]), CHEST(9, 6.4),
    ] },
  { who: 'Gardener', size: [13, 10], stand: [8.4, 4.4], lamps: [{ x: 6.5, y: 4, up: 2.6, strong: 9, color: 0xf0ffc0, far: 9 }],
    says: ['Come in, but watch your feet. There may be a seedling under them.', 'I started with one fern. That was two years ago.', 'Don\u2019t put your fingers near the big one with the teeth. It bites.'],
    furniture: [
      it('plant shelf', [3.1, 1.35], [1, 1, 4, 1], 'Flowerpots', [3, 2.6], 1.6, 2.3, ['Eighteen pots, and each one has a name written on it. This one is Susan.', 'Somebody has watered all of these today.']),
      plain('plant shelf', [9.9, 1.35], [8, 1, 11, 1]),
      it('leafy bed', [6.5, 2.3], [5, 1, 7, 3], 'Bed', [4.4, 3.2], 2.4, 1.6, ['There are leaves growing on the blanket. Somebody still sleeps here.', 'The flowers on the headboard are real.']),
      it('great leaf', [2.1, 5], [1, 4, 2, 5], 'Giant Fern', [3.6, 5.3], 1.8, 2.6, ['It\u2019s so tall that it has to bend at the ceiling.', 'You could shelter from the rain under one of these leaves.']),
      it('flytrap', [10.6, 4.6], [10, 4, 10, 4], 'Flytrap', [10.4, 5.8], 1.6, 2.3, ['Snap! It just missed your sleeve.', 'A sign on the pot says \u201cALREADY FED TODAY. DO NOT BELIEVE IT.\u201d']),
      plain('great leaf', [2, 7.9], [1, 7, 2, 7]), CHEST(11, 7.4),
    ] },
  { who: 'Kite Maker', size: [15, 9], stand: [6.7, 4.8], lamps: [{ x: 7.5, y: 3, up: 2.4, strong: 10, color: 0xfff4d0, far: 10 }],
    says: ['Hello! I make kites. The ones on the ceiling are finished.', 'On a windy day I fly six at once. My arms are very tired afterwards.', 'I sleep in the hammock. After a day with kites, a bed feels too still.'],
    furniture: [
      it('spools', [3, 1.35], [1, 1, 4, 1], 'Spools of String', [3, 2.6], 1.6, 1.9, ['Enough kite string to reach the next town and come back.', 'Every color of string, except green. Somebody has run out of green.']),
      it('window seat', [7.5, 1.35], [6, 1, 8, 1], 'Window Seat', [7.5, 2.6], 1.6, 1.5, ['From here you can see which way the wind is blowing.', 'The cushions are warm from the sun.']),
      it('hammock', [11.6, 2.4], [9, 2, 13, 2], 'Hammock', [11.6, 3.7], 1.8, 1.7, ['It\u2019s swinging gently. Nobody is in it.', 'Getting in looks easy. Getting out looks hard.']),
      it('kite bench', [3.9, 5.1], [2, 4, 4, 5], 'Unfinished Kite', [4, 6.4], 1.7, 1.4, ['The paint on this kite is still wet.', 'It only needs a tail.']),
      it('red chair', [11, 5.6], [10, 5, 11, 5], 'Armchair', [11, 6.6], 1.5, 1.6, ['A big red armchair, with bits of string all over it.']),
      plain('kites', [7.5, 2.2]), CHEST(13, 7),
    ] },
  { who: 'Plumber', size: [11, 9], stand: [7.7, 3.4], lamps: [{ x: 5.5, y: 4, up: 2.3, strong: 9, color: 0xd0f4ff }],
    says: ['Sorry about the water. I\u2019m a plumber, so everybody\u2019s pipes get mended before mine.', 'The ducks moved in on the second day. I didn\u2019t have the heart to say no.', 'If you find a brass tap under there, it\u2019s the one that turns this off.'],
    furniture: [
      it('wet kitchen', [5.5, 1.4], [3, 1, 7, 1], 'Sink', [6.4, 2.7], 1.7, 1.9, ['The sink is full, and the water is running over the edge.', 'You turn the tap. Now it runs a little faster.']),
      it('high bed', [9, 2.5], [8, 1, 9, 3], 'Bed on Bricks', [7.5, 2.7], 1.9, 1.9, ['The bed has been put up on bricks to keep it dry.', 'There\u2019s a fishing rod beside the pillow.']),
      it('raft table', [5.2, 5.2], [4, 4, 6, 5], 'Floating Table', [5.2, 6.5], 1.7, 1.3, ['The table is floating. Tea is still served on it.', 'You push it gently, and it drifts back.']),
      hobby(2, [1.9, 3.7], [3.1, 4]), plain('water', [5.5, 4.65]), CHEST(9, 6.8),
    ] },
  { who: 'Mapmaker', size: [13, 9], stand: [6.6, 4], lamps: [{ x: 4.2, y: 4.8, up: 2.2, strong: 8 }, { x: 10, y: 4, up: 2.3, strong: 6 }],
    says: ['I draw maps. The floor is a map too, so you\u2019re standing in the sea just now.', 'I\u2019ve drawn every road in this land, and walked about half of them.', 'If you find a place that isn\u2019t on my map, please come and tell me.'],
    furniture: [
      it('map wall', [6.5, 1.3], [4, 1, 8, 1], 'Wall Map', [6.5, 2.6], 1.7, 2.6, ['A map of all the lands. A red line shows somebody\u2019s journey.', 'There\u2019s a red cross on the mountains, and no note to say why.']),
      it('map table', [4.2, 4.9], [3, 4, 5, 5], 'Map Table', [4.2, 6.3], 1.9, 1.4, ['A map with real hills on it, and a tiny ship sailing round them.', 'The ink is still wet along the coast.']),
      it('great globe', [10, 4.9], [9, 4, 10, 5], 'Globe', [10, 6.4], 1.9, 2.4, ['It turns by itself, very slowly.', 'You find the town you\u2019re in. It\u2019s smaller than your fingertip.']),
      it('scrolls', [11, 1.5], [10, 1, 11, 1], 'Rolled Maps', [10.9, 2.7], 1.6, 1.8, ['Dozens of old maps. One is labeled \u201cWRONG, BUT PRETTY.\u201d']),
      CHEST(2.1, 1.8, [3.4, 2.7]),
    ] },
  { who: 'Nurse', size: [11, 9], stand: [5.3, 3.2], lamps: [{ x: 5.5, y: 4, up: 2.3, strong: 9, color: 0xffe0c8 }],
    says: ['Shh, please. The twins have only just gone to sleep.', 'You can play with the train if you like. Everybody does.', 'They want to be duelists when they grow up. Or horses.'],
    furniture: [
      it('cribs', [2.8, 2.1], [1, 1, 4, 2], 'Sleeping Twins', [2.8, 3.7], 1.9, 2.6, ['Two babies, both fast asleep.', 'One of them smiles in their sleep.']),
      it('toy shelf', [8, 1.35], [6, 1, 9, 1], 'Toys', [8, 2.6], 1.6, 1.9, ['Three bears and a great many balls.', 'The smallest bear has been hugged until its ears went flat.']),
      it('toy train', [7.8, 5], [6, 4, 8, 5], 'Toy Train', [7.6, 6.7], 2.1, 1.5, ['The train goes round and round, with two bears and a rabbit aboard.', 'Choo choo! You said that out loud.']),
      it('rocking horse', [2.5, 5.5], [2, 5, 2, 5], 'Rocking Horse', [3.7, 6.2], 1.7, 1.7, ['It\u2019s rocking all by itself.', 'You\u2019re a little too big for it. You check twice.']),
      CHEST(9, 7.4),
    ] },
  { who: 'Librarian', size: [13, 10], stand: [6.5, 4.6], lamps: [{ x: 3, y: 6.6, up: 1.7, strong: 9, color: 0xffb060, far: 6 }, { x: 6.5, y: 3, up: 2.4, strong: 8, color: 0xffc070 }, { x: 10, y: 6.8, up: 2, strong: 6, color: 0xffb060 }],
    says: ['This was the wine cellar. Then I ran out of shelves upstairs.', 'You may borrow any book you like. Just bring it back dry.', 'Please don\u2019t chase the flying book. It comes down when it\u2019s hungry.'],
    furniture: [
      it('book stack', [2.9, 1.35], [1, 1, 4, 1], 'Old Books', [2.9, 2.6], 1.7, 2.4, ['\u201cOne Hundred Soups.\u201d Ninety of them are turnip soup.', '\u201cHow to Win at Cards.\u201d The last page is missing.']),
      it('book stack', [10.1, 1.35], [8, 1, 11, 1], 'Storybooks', [10, 2.6], 1.7, 2.4, ['\u201cThe Dragon Who Was Afraid of Mice.\u201d It has pictures.', 'A pressed flower falls out of a book. You put it back.']),
      plain('book stack', [2.9, 4.5], [1, 4, 4, 4]), plain('book stack', [10.1, 4.5], [8, 4, 11, 4]),
      hobby(1, [6.5, 2.4], [6.5, 3.6]),
      it('reading corner', [2.2, 7.2], [1, 6, 3, 7], 'Reading Chair', [4.5, 7.3], 2.4, 1.6, ['A deep green chair and a stack of books, for a long evening.', 'The top book is open at a chapter called \u201cThe End, Part One.\u201d']),
      plain('loose book', [6.5, 4.4]), CHEST(11, 7.4),
    ] },
  { who: 'Baker', size: [11, 9], stand: [3.2, 3.6], lamps: [{ x: 3.2, y: 3.4, up: 1.1, strong: 9, color: 0xff9a45, far: 6 }, { x: 7, y: 4.6, up: 2.3, strong: 7 }],
    says: ['Good timing! The bread comes out of the oven in a minute.', 'I get up at three in the morning, so that you can have toast at eight.', 'The secret is butter. If that doesn\u2019t work, the secret is more butter.'],
    furniture: [
      it('bread oven', [3.3, 1.75], [1, 1, 4, 2], 'Oven', [4.4, 3.2], 1.9, 2.4, ['It\u2019s hot, and it smells wonderful.', 'Four loaves inside, and one of them is shaped like a duck.']),
      it('bread rack', [8.3, 1.35], [6, 1, 9, 1], 'Bread', [8.2, 2.6], 1.7, 2.3, ['Loaves, rolls and rings, all from this morning.', 'A note says \u201cONE EACH.\u201d There are crumbs on the note.']),
      it('dough table', [3.4, 5.4], [2, 5, 4, 5], 'Dough', [3.4, 6.5], 1.7, 1.4, ['The dough in the blue bowl is growing while you watch.', 'You poke the dough. It slowly un-pokes itself.']),
      it('flour', [9, 4.2], [8, 4, 9, 4], 'Flour Sacks', [7.6, 4.6], 1.8, 1.4, ['Three sacks of flour. There\u2019s about one more sack of it on the floor.']),
      CHEST(9, 7),
    ] },
  { who: 'Musician', size: [13, 9], stand: [5.4, 3.6], lamps: [{ x: 6.5, y: 3.6, up: 2.8, strong: 13, color: 0xffe8b0, far: 8 }],
    says: ['Welcome to the concert! It never really stops, so you aren\u2019t late.', 'The piano plays by itself. I just turn the pages.', 'The frogs only know one song. It\u2019s about a pond.'],
    furniture: [
      it('piano', [3.2, 3], [2, 2, 4, 3], 'Piano', [3.2, 4.7], 2, 2.2, ['The keys are moving, but nobody is sitting there.', 'You press a key. The piano politely plays the right one.']),
      it('harp', [6.7, 1.9], [6, 1, 6, 1], 'Harp', [6.8, 2.8], 1.5, 2.3, ['You pluck a string. It rings for a long time.']),
      it('drums', [9.8, 2.8], [8, 2, 10, 2], 'Drums', [9.8, 4], 1.7, 1.9, ['Boom. That was louder than you meant it to be.', 'A note from the neighbors says \u201cPLEASE.\u201d']),
      hobby(6, [3.4, 6.2], [4.9, 6.5]), CHEST(11, 6.6),
    ] },
  { who: 'Cat Keeper', size: [11, 9], stand: [5, 3.4], lamps: [{ x: 5.5, y: 4, up: 2.3, strong: 10, color: 0xffe4c0 }],
    says: ['Hello! I live with seven cats. They let me stay because I open the tins.', 'You can stroke the gray one. She\u2019s the friendly one.', 'I only wanted one cat. The other six heard about it.'],
    furniture: [
      it('cat tree', [2.5, 2], [1, 1, 3, 2], 'Cat Tree', [2.8, 3.4], 1.8, 2.8, ['Three cats, one on each floor. The white one is asleep.', 'The black cat looks at you, then looks at your lunch.']),
      it('cats\u2019 chair', [8.2, 2], [7, 1, 8, 2], 'Cats\u2019 Chair', [8, 3.4], 1.8, 1.9, ['There are two cats on this chair, so nobody else ever sits on it.', 'It used to be all blue. Now it\u2019s partly cat hair.']),
      it('cat basket', [2.4, 5.7], [1, 5, 2, 5], 'Sleepy Cat', [3.8, 6], 1.7, 1.3, ['Purrrr.', 'She opens one eye, sees you, and goes back to sleep.']),
      it('bowls', [9.4, 4.6], [9, 3, 9, 5], 'Cat Bowls', [8.2, 4.7], 1.6, 1, ['Two bowls of milk and two bowls of fish.', 'The bowls have names on them: Button, Soup, Admiral and Kevin.']),
      plain('walking cat', [5.6, 4.6]), CHEST(9, 7),
    ] },
  { who: 'Stargazer', size: [11, 10], stand: [7.6, 4.4], lamps: [{ x: 5.5, y: 4.4, up: 2.6, strong: 8, color: 0xa8c0ff, far: 8 }, { x: 2.6, y: 2.4, up: 1.6, strong: 4, color: 0xffd890, far: 5 }],
    says: ['I study the stars. I painted these on the wall for cloudy nights.', 'The big telescope shows you the moon. Please don\u2019t point it at the neighbors.', 'I\u2019ve counted four thousand stars so far. I count the same ones twice to be sure.'],
    furniture: [
      it('star chart', [3.4, 1.35], [1, 1, 4, 1], 'Star Chart', [3, 2.4], 1.6, 2.8, ['A chart of the night sky. These stars are called the Shopping Cart.', 'One star has been drawn in with a different pen, and a question mark.']),
      it('great telescope', [5.5, 4.3], [4, 3, 6, 5], 'Telescope', [5.5, 6.7], 2.6, 2.5, ['You look through it and see the moon, very close.', 'You look through the wrong end. Everything is tiny.']),
      it('night bed', [9.1, 2.5], [8, 1, 9, 3], 'Bed', [7.5, 2.8], 1.9, 1.7, ['The bed is still made. It gets used in the daytime.', 'There\u2019s a moon carved on the headboard.']),
      it('red chair', [2.1, 7], [1, 6, 2, 7], 'Armchair', [3.6, 7.4], 1.8, 1.6, ['A good chair for looking up.']),
      plain('twinkle', [5.5, 1]), CHEST(9, 7.6),
    ] },
  { who: 'Boat Builder', size: [15, 10], stand: [4, 4.2], lamps: [{ x: 7.5, y: 5.2, up: 2.8, strong: 11, color: 0xffd8a0, far: 9 }],
    says: ['I built this boat indoors. Yes, I know. It doesn\u2019t fit through the door.', 'My plan is to take the roof off. My family doesn\u2019t like my plan.', 'She\u2019ll be finished in spring. I didn\u2019t say which spring.'],
    furniture: [
      it('tool wall', [3, 1.35], [1, 1, 4, 1], 'Tools', [3, 2.6], 1.7, 2.6, ['Hammers, saws and drills, each on its own hook.', 'There\u2019s an outline where the good hammer should be.']),
      it('big boat', [7.5, 4.8], [5, 3, 9, 5], 'Boat', [7.5, 7], 2.8, 2.6, ['A real boat, nearly finished. It\u2019s wider than the door.', 'The name is painted on the back: \u201cPATIENCE.\u201d']),
      it('timber', [12.3, 2.1], [11, 1, 13, 2], 'Timber', [12, 3.6], 1.9, 1.9, ['Ten logs, and they smell of pine.', 'Somebody has written \u201cMAST?\u201d on the longest one.']),
      it('anchor', [2.2, 6.8], [1, 6, 2, 6], 'Anchor', [3.6, 6.9], 1.7, 2, ['It\u2019s very heavy. The floor bends a little under it.']),
      CHEST(13, 7.4),
    ] },
  { who: 'Painter', size: [13, 9], stand: [5.5, 4.4], lamps: [{ x: 6.5, y: 4, up: 2.7, strong: 10, color: 0xffffff, far: 9 }],
    says: ['I\u2019m painting a portrait. The turnip is my model. It never moves, so it\u2019s perfect.', 'People asked me to paint them, but people won\u2019t sit still.', 'Careful, some of that paint on the floor is wet.'],
    furniture: [
      it('portraits', [6.7, 1.35], [0, 0, 0, 0], 'Portraits', [6.5, 2], 1.7, 2.7, ['Five paintings, and all five are of the same turnip.', 'You like the blue one best.']),
      it('easel', [3.9, 4.7], [3, 4, 4, 4], 'Easel', [4, 6], 1.7, 2.3, ['A painting of the turnip, nearly done.', 'The brush is still wet.']),
      hobby(4, [8, 4.5], [8, 5.8]),
      it('canvases', [1.8, 1.8], [1, 1, 2, 1], 'Spare Canvases', [2.2, 2.7], 1.6, 1.6, ['One is painted all yellow. The label says \u201cSUN, VERY CLOSE.\u201d']),
      CHEST(11, 6.8),
    ] },
  { who: 'Hen Keeper', size: [11, 9], stand: [6, 3], lamps: [{ x: 5.5, y: 4, up: 2.3, strong: 9, color: 0xffd8a0 }],
    says: ['This is the hens\u2019 house, really. I just pay for it.', 'We have fresh eggs every day. That big spotted one isn\u2019t from any of my hens.', 'Two of them sleep on my bed. I sleep on what\u2019s left.'],
    furniture: [
      it('nest boxes', [3.1, 1.35], [1, 1, 4, 1], 'Nests', [3.1, 2.6], 1.7, 2.4, ['Some nests have a hen in them, and some have eggs.', 'A hen looks at you until you put the egg back.']),
      it('shared bed', [9, 2.5], [8, 1, 9, 3], 'Bed', [7.5, 2.8], 1.9, 1.7, ['There are two hens on the bed. They look comfortable.', 'There\u2019s an egg under the pillow.']),
      hobby(0, [2.9, 5.2], [3.2, 6.5]), plain('hens', [5.9, 4.6]), CHEST(9, 6.8),
    ] },
  { who: 'Cook', size: [11, 9], stand: [7.4, 4.3], lamps: [],
    says: ['Come in and get warm. There\u2019s soup in the pot, if you\u2019re hungry.', 'It\u2019s my grandmother\u2019s recipe. It takes all day, so I start again every evening.', 'Don\u2019t mind the cat. He has already had two dinners.'],
    furniture: [
      FIRE(5.5),
      thing('shelf', [2.95, 1.4], [2, 1, 3, 1], 'Bookshelf', [2.6, 2.6], 1.6, 2.6, ['It\u2019s all cookbooks, and most of them have soup on them.', 'Somebody has pressed a flower between two cookbooks.']),
      CAT(4.4, 2.9), thing('armchair', [6.75, 2.75], [6, 2, 6, 2], 'Armchair', [6.2, 3.7], 1.3, 1.6, ['A soft chair by the fire. There\u2019s cat hair on it.']),
      thing('bed', [9, 2.4], [8, 1, 9, 3], 'Bed', [7.5, 2.6], 1.8, 1.6, ['A patchwork quilt. Every square is from a different old shirt.']),
      thing('kitchen', [1.45, 4], [1, 3, 1, 4], 'Kitchen', [2.6, 4], 1.5, 2.3, ['Bread, still warm. A note says \u201cHANDS OFF.\u201d', 'Sage and mint, hung up to dry.']),
      thing('table', [3, 6.5], [1, 6, 4, 6], 'Table', [3, 5.5], 1.5, 1.5, ['Two cups of tea and half a game of cards.', 'Somebody has carved a tiny dragon into the edge of the table.']),
      CHEST(9, 5.5), { piece: 'plant', at: [1.5, 7.5], on: [1, 7, 1, 7] }, { piece: 'barrel', at: [9.4, 7.4], on: [9, 7, 9, 7] },
    ] },
]

export const cottageName = (n: number): string => `cottage ${n % DWELLINGS.length}`
/** Which of them a door leads to: a land has fewer cottages than there are kinds, so it has each no more than once. */
export const dwellingBehind = (sim: Sim, door: Site): number => (sim.town ? dwellingIn(sim, sim.town, door) : door.id)
/** What somebody is who lives in a cottage, which is to be seen from the street as well. */
export const ownerOf = (sim: Sim, town: Site, door: Site): string => DWELLINGS[dwellingIn(sim, town, door) % DWELLINGS.length].who
function dwellingIn(sim: Sim, town: Site, door: Site): number {
  const { region, id } = town, nth = sim.world.sites.filter(s => s.kind === 'town' && s.region === region).findIndex(s => s.id === id)
  // The house at the second door was something else once: it has whoever is neither of the other two of its town, by counting back from those whom the first towns leave out.
  return region * 4 + (door.id === 2 ? 20 - nth : nth * 2 + door.id)
}
/** The two of a town come one after the other, and so are never the same one of its people. */
export const cottages: Furnished[] = DWELLINGS.map(({ who, size, stand: [x, y], says, furniture, lamps }, n) => home(cottageName(n), size, furniture, lamps, [{ x, y, facing: Math.PI / 2, as: who, lines: says }], undefined, { seed: 5150, skip: n % 3, title: `${who}\u2019s Cottage` }))
