// What each town is known for: something large in the middle of it that no other town of its land's few has, which is how one remembers where one is. How they look is in
// art/towns/boasts, and what moves about them in render/shows/towns.ts, both by the same number.

export interface Boast {
  name: string
  /** How high its name hangs. */
  tall: number
  prompt?: string
  lines: string[]
}

const say = (name: string, tall: number, prompt: string, ...lines: string[]): Boast => ({ name, tall, prompt, lines })

export const BOASTS: readonly (readonly Boast[])[] = [
  [
    say('The Carousel', 4, 'Watch the carousel', 'Eight white horses, and not one of them has ever overtaken another.', '\u201cONE RIDE: ONE COPPER. TWO RIDES: STILL ONE COPPER, WE\u2019RE NOT MONSTERS.\u201d', 'The horses are painted knights\u2019 horses. The knights are at lunch.'),
    say('The Polite Sunflower', 4.6, 'Greet the sunflower', 'It bows. You bow. It bows again. This could go on.', 'It has turned its back on the sun to look at you. You feel chosen, and a little warm.', '\u201cPLEASE DON\u2019T FEED IT COMPLIMENTS. IT WON\u2019T FIT.\u201d'),
    say('The Late Knight', 5, 'Look up at the clock', 'On the hour a knight comes out, strikes the bell, and says sorry for being late.', 'It is ten past. It has been ten past since the wedding.', 'The knight goes round, and round, and has never once been hit.'),
    say('The Bell in the Grass', 3.2, 'Knock on the bell', 'It was too heavy for the tower. Now a hen lives in it, and the hen is very loud.', 'You knock. It hums for a while in your teeth.', 'Inside, a hen looks up from an egg as though you had walked in on a meeting.'),
  ],
  [
    say('The Ship That Stayed', 5.4, 'Hail the ship', 'She came in on a very high tide, and has been waiting for the next one for sixty years.', 'The captain waves. The crew are bailing, out of habit.', 'Painted on the stern: \u201cNearly Off.\u201d'),
    say('The Town Whale', 3.6, 'Wave to the whale', 'It blows. Everybody on the north quay puts up an umbrella without looking.', 'It eats what is thrown to it, which is mostly blue commons.', 'It isn\u2019t stuck. It says it likes the acoustics.'),
    say('The Dealer', 3.8, 'Look at its cards', 'Eight arms, eight hands, and it still wants a mulligan.', 'It deals. It cuts. It deals again. Everybody else at the table is also it.', 'You see one of its cards. It sees you see it. It turns a deeper purple.'),
  ],
  [
    say('The Slow Wheel', 5.6, 'Look up at the wheel', 'One turn takes an evening. People get on with a book and get off with a different opinion.', 'The gondolas are coffins. \u201cThe view is to die for,\u201d says the sign, and then: \u201cSorry.\u201d', 'Somebody in the top one has been asking to come down since Thursday.'),
    say('The Giant\u2019s Teatime', 3.8, 'Shake a finger', 'The hand came up one night, holding a cup. Every afternoon somebody fills it.', 'It gives you a small wave. Nobody has been brave enough to ask about the rest.', 'You offer sugar. Two fingers go up.'),
    say('The Cat', 4.6, 'Look at the cat', 'It is a statue. It is a statue. It just blinked.', 'The town was built round it. The cat has always looked as though it allowed this.', '\u201cDO NOT PET.\u201d Under it, in older paint: \u201cPET.\u201d'),
    say('The Lantern Tree', 4.8, 'Look up into the tree', 'A lantern for everybody who moved away. A few of them are for people who only went to the shop.', 'It has no leaves, and has decided to make up for it.', 'One of the lanterns swings, though there isn\u2019t any wind. It\u2019s showing off.'),
  ],
  [
    say('The Kettle', 4.2, 'Listen to the kettle', 'It is always just about to boil. The whole town talks a little faster because of it.', '\u201cTEA: FREE. LID: DO NOT.\u201d', 'It whistles a note that dogs dislike and goblins dance to.'),
    say('Little Ember', 3.8, 'Look at the volcano', 'The smallest volcano in the red lands. It\u2019s doing its best.', 'It has a fence, a bucket and a birthday.', 'It goes off. Nobody looks round. Somebody turns over a sausage.'),
    say('Old Thumper', 4.8, 'Watch the hammer', 'It has struck once every few seconds since the town was founded. Nobody has ever said what it\u2019s making.', 'It\u2019s flat now. It was flat last year, too.', 'A goblin times his snoring by it.'),
  ],
  [
    say('Grandmother Snail', 4, 'Greet the snail', 'She set out for the next town in the spring of last year. She can still see the inn.', 'There\u2019s a house on her back, and somebody in it who never gets lost.', 'She looks at you with one eye, and with the other at your sandwich.'),
    say('The Mushroom Choir', 3.6, 'Listen to the choir', 'Five parts, no words. The small one comes in early, every time.', 'They only know songs about rain.', 'You clap. They go a darker shade of red.'),
    say('The Everybody Tree', 5.8, 'Look up into the tree', 'Three families, an owl, and a swing with a waiting list.', 'Every window has a ladder. Every ladder has a squirrel who thinks that it\u2019s his.', 'It drops a leaf on you. You\u2019ve been noticed.'),
  ],
  [
    say('The Long Mill', 6, 'Watch the mill', 'It grinds nothing at all. It just doesn\u2019t like to sit still in a wind like this.', 'Each sail has been patched with somebody\u2019s good curtains.', 'It creaks out a tune. The tune is about needing oil.'),
    say('The Sheep on a String', 5, 'Wave to the sheep', 'They tied a balloon to her to weigh the wind, and she has refused to come down since.', '\u201cBAA,\u201d from a long way up. It sounds smug.', 'On a clear day she can see all six keeps. On the other days she tells them she can.'),
    say('The Tall Stones\u2019 Tea', 3.8, 'Join them', 'Three stones about a stone table. You never see them move. The cups do get emptier.', 'There is a fourth chair. It has your name on it, spelled wrong.', 'The one with the hat is winning, by the look of the cards.'),
  ],
  [
    say('The Town Cloud', 4.6, 'Look at the cloud', 'It is the only cloud for a hundred miles, and they keep it on a rope.', 'It rains on one flower, all day, very carefully.', '\u201cCLOUD: SUNDAYS ON THE SQUARE, MONDAYS OVER THE WASHING OF WHOEVER LOST.\u201d'),
    say('The Hour', 4.8, 'Watch the sand', 'When it runs out they turn it over, and everybody says how the time flies.', 'There\u2019s a very small beach in there, and a very small towel.', 'It takes exactly an hour. An hour is however long it takes.'),
    say('The Well That Wasn\u2019t', 4, 'Peer into the hole', 'They dug for water, and found a sock. They dug deeper. They found the other one.', 'The bucket goes down. The bucket comes up. There is a note in it: \u201cNO.\u201d', 'The bones round it are from an earlier well.'),
  ],
  [
    say('The Brass Hen', 4.2, 'Wind up the hen', 'She lays a cogwheel every morning. Nobody has dared to sit on one.', 'Peck. Peck. Tick. Peck.', 'The key in her back turns by itself. She prefers not to discuss it.'),
    say('The Marble', 4.8, 'Watch the marble', 'Round, and round, and down. Then a small lift, and nobody breathes until it\u2019s up.', 'Bets are taken on whether it gets to the bottom. It always does. People lose anyway.', 'It has a name. It\u2019s Kevin.'),
    say('The Quarrel', 4.6, 'Watch the wheels', 'Two great wheels that have turned each other round since anyone can remember. Each says the other started it.', 'Oil them, and they go faster. Don\u2019t, and they sulk.', 'Take one out and see what stops. (They did. It was the baker.)'),
  ],
  [
    say('The Claw', 4.8, 'Watch the claw', 'It comes down. It closes, ever so gently. It goes up with nothing.', 'It has come very close to the bear eleven times. The bear has stopped flinching.', '\u201cSKILL GAME,\u201d says the plate. Somebody has scratched a question mark after it.'),
    say('The Unopened Box', 4.4, 'Look at the box', 'It floats, it hums, it has no lid. It was delivered to the wrong town, and they\u2019ve kept it.', '\u201cTHIS WAY UP,\u201d on all of its sides.', 'It turns a corner toward you. That\u2019s the nearest it comes to hello.'),
    say('The Magnet', 4.2, 'Hold on to your buckles', 'It has eleven spoons, a gate and a very embarrassed knight\u2019s helmet.', 'Your deck box leans toward it. You lean the other way.', 'They only meant to find a needle.'),
  ],
]

/** What a town has, by its land and its number among the towns there. */
export const boastOf = (region: number, nth: number): Boast => BOASTS[region][nth % BOASTS[region].length]
