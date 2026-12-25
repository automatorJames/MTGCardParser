// How bounties are made once the written ones run out, or now and then between them: words with blanks in them, which the
// game's server fills in. {name} and {creature} are the hunted one's, {thing} is what was lost, and {color} a color.

import type { Mark, Rule } from './written.ts'

/** The marks a made one can have: those that do for any creature. The rest are worn, and have to be fitted. */
export type AnyMark = Extract<Mark, 'gold' | 'ghost' | 'giant' | 'tiny'>
interface Lines { titles: string[]; notices: string[]; greet: string[]; beaten: string[]; thanks: string[] }

export const NAMES = [
  'Percival', 'Dolores', 'Old Gregory', 'Nibs', 'Horace', 'Prudence', 'Mister Lunch', 'Agatha', 'Rufus', 'Clementine', 'Bartholomew', 'Dot', 'Ferdinand', 'Mildred',
  'Uncle Pip', 'Hortense', 'Crumb', 'Leopold', 'Beatrix', 'Moss', 'Theodora', 'Gus', 'Lavinia', 'Tuesday', 'Humphrey', 'Biscuit', 'Constance', 'Wilbur', 'Fig', 'Euphemia',
]

export const GIVERS = [
  'Alda, candle maker', 'Dorin, who mends gates', 'Elsbeth, toll keeper', 'Hale, shepherd', 'Orla, map seller', 'Tobias, sexton', 'Wenna, dairymaid', 'Corin, ferryman',
  'Kai, sponge diver', 'Rill, umbrella maker', 'Nettle, herbalist', 'Sable, on the night watch', 'Farrow, farrier', 'Ruska, chimney sweep', 'Eamon, hedge trimmer', 'Sylvie, puppet maker',
  'Arden, surveyor', 'Hob, handyman', 'Skye, kite flier', 'Juniper, jam maker', 'Zeph, weather clerk', 'Lathe, button turner', 'Winnie, piano tuner', 'Calder, who counts the ducks',
]

export const MADE_HUNTS: Record<AnyMark, Lines> = {
  gold: {
    titles: ['the Overdressed', 'Worth Every Penny', 'Who Was Dipped', 'the Unspendable'],
    notices: [
      'Somebody left the {creature} out in a gold rain, and it\u2019s been unbearable ever since. It won\u2019t sit on anything we own. Please bring it down a step. One step would do.',
      '{name} is gold right through, and knows it. It stands in the road at noon so that nobody can see where they\u2019re going. Three carts are in the ditch, and all three drivers said how pretty it was.',
      'The bank has asked me to say that {name} isn\u2019t a deposit, may not be chipped, and has bitten the manager. The bank would like it moved.',
    ],
    greet: ['Careful. You\u2019re getting fingerprints on the view.', 'Do squint. Everybody does.', 'I\u2019m not for sale. Go on, ask.'],
    beaten: ['You\u2019ve scratched me. I was priceless, and now I\u2019m used.', 'Fine. But I\u2019m still the best dressed one here.', 'Don\u2019t bite me. I know you want to check.'],
    thanks: ['It\u2019s put on a coat! A brown one! We\u2019re all so proud.', 'I can look out of my window again. It\u2019s a dull view. I love it.'],
  },
  ghost: {
    titles: ['Who Didn\u2019t Notice', 'the Late', 'Mostly Weather', 'Back for the Hat'],
    notices: [
      'The {creature} died on a Tuesday. By Thursday it was back for its hat. We gave it the hat. That was a month ago, and I believe it\u2019s forgotten what comes next.',
      '{name} walks through my house every night at two. I mean through it. The wall, the stove, my husband. He says that it tickles. I say that it\u2019s rude.',
      'I\u2019ve been haunted before, and I\u2019ve no complaints. But {name} hums. It\u2019s always the same four notes, and it won\u2019t do the fifth.',
    ],
    greet: ['Boo. No? It used to be enough.', 'You look as if you\u2019d seen a... oh. Right.', 'Don\u2019t get up. I couldn\u2019t, for the longest time.'],
    beaten: ['Well. I\u2019ve died worse.', 'I\u2019ll see myself out. Through the wall, thanks.', 'So that\u2019s what I\u2019d left undone. Losing.'],
    thanks: ['It\u2019s so quiet. Nobody tell me whether that\u2019s worse.', 'Gone! It left the hat. We\u2019ve decided not to touch the hat.'],
  },
  giant: {
    titles: ['Quite Enough of It', 'Who Blocks the Sun', 'in Large', 'the Second Helping'],
    notices: [
      'We thought {name} was a hill. We put a bench on it, and had the harvest picnic there. Then the hill got up and went for a walk, and it still has our bench.',
      'The {creature} keeps growing. On Monday it looked in at my window. On Friday it looked in at my chimney. I\u2019ve run out of places to be looked at in.',
      '{name} isn\u2019t wicked. It\u2019s only that it is so very large, and so fond of lying down, and that this is such a small village.',
    ],
    greet: ['Speak up! You\u2019re a long way down!', 'Is that you shouting, or is it my knee?', 'Oh, good. I\u2019d hoped somebody would come up to my ankle.'],
    beaten: ['Mind out. I\u2019m going to sit. MIND OUT.', 'So this is what the ground is like. It\u2019s nice.', 'That\u2019ll hurt, when the news gets up here.'],
    thanks: ['We felt the thump from here! There\u2019s a pond now. The ducks are delighted.', 'Sunlight! In my own garden! I\u2019ve planted all the wrong things.'],
  },
  tiny: {
    titles: ['the Overlooked', 'the Abridged', 'Size of a Teapot', 'Not to Be Stepped On'],
    notices: [
      'Do not laugh. I laughed. {name} is the size of a loaf of bread, and it has held the bridge against all of us since Sunday.',
      'Somebody has shrunk the {creature}, and it blames me, as I was standing nearest. It lives in my coat now, and comes out at supper to give speeches.',
      '{name} would like it known that it\u2019s exactly as dangerous as before. It has asked me to write that down. It\u2019s standing on my hand.',
    ],
    greet: ['Down here. No, DOWN here. You\u2019ll regret the bending.', 'I\u2019ve beaten bigger than you. They\u2019re all bigger. That\u2019s the point.', 'I\u2019ve a very long shadow in the evenings, you know.'],
    beaten: ['Tell them that I was taller.', 'Put me down. Gently. We\u2019ll call it a draw.', 'I\u2019d have won if you\u2019d been standing in a hole.'],
    thanks: ['It bowed to me on its way out. I very nearly saw it.', 'Peace! I\u2019ve shaken out my coat twice, to be sure.'],
  },
}

/** A thing brought back once may be lost again, by the same one who lost it the first time. */
export const LOST_AGAIN = {
  name: '{thing}, Again',
  notices: [
    'This is awkward. You\u2019ll remember {thing}. You were so kind about it. Well, it\u2019s gone again. I only looked away to tell somebody how you\u2019d found it.',
    'Once is bad luck. Twice is {thing}. I\u2019ve begun to think that it goes on purpose. Would you mind? You know what it looks like.',
    'I locked up {thing} with three locks. The locks are all still here. I\u2019ve checked them. I\u2019m very pleased with the locks.',
    'A man offered to guard {thing} for me. He had a kind face and a large sack, and I see now that I should have asked about the sack.',
    'We held a party for the return of {thing}. Everybody came. Everybody left. One of them, it seems, didn\u2019t leave empty-handed.',
  ],
  found: ['There it is. It looks as if it had been expecting you.', 'You nod to each other. You\u2019ve met.', 'It hasn\u2019t gone far. It never does. It likes to be looked for.'],
  thanks: ['I\u2019m tying it to my wrist. Don\u2019t laugh. Help me with the knot.', 'Welcome home, you. And you. You ought to have a key by now.', 'I\u2019ll put it somewhere safe. ...Don\u2019t look at me like that.'],
}

export interface Asked { name: string; notice: string; thanks: string; wants: Omit<Rule, 'color'> & { count: number; different?: boolean; /** Of whichever color comes up. */ anyColor?: boolean }; coins: number; card?: 'uncommon' | 'rare' }

/** There is a new one every day, so the coins on top of the cards' worth are few, and there are no cards: gathering for these is no living (TradeRouteTests). */
export const MADE_COLLECTIONS: Asked[] = [
  { name: 'A Little More {color}', notice: 'My front room wants something {color}. I\u2019ve tried a cushion. Four different {color} cards, please, and nothing that moves about at night.',
    wants: { anyColor: true, count: 4, different: true }, thanks: 'That\u2019s the room finished! Now I\u2019ll have to do the hall.', coins: 15 },
  { name: 'A Fair Fight', notice: 'My two boys play duels on the stairs, and only one of them has any creatures. Five of any kind, please. It\u2019s been very one-sided, and very loud.',
    wants: { type: 'Creature', count: 5 }, thanks: 'They\u2019re evenly matched now. It\u2019s twice as loud. Thank you, I think.', coins: 15 },
  { name: 'Quick, Quick', notice: 'I\u2019m told that I\u2019m slow to act. I thought about that for a month, and now I mean to do something about it. Three different instants, please. There\u2019s no hurry.',
    wants: { type: 'Instant', count: 3, different: true }, thanks: 'Right! Now! Go! ...Just let me sit down first.', coins: 15 },
  { name: 'By the Book', notice: 'I teach the evening class in sorcery. We\u2019ve no books, so I draw on the wall, and the wall is full. Three different sorceries, please, and then we can wash the wall.',
    wants: { type: 'Sorcery', count: 3, different: true }, thanks: 'The class is delighted. One of them is a newt, but a delighted newt.', coins: 15 },
  { name: 'Under a Spell', notice: 'The doctor says that I\u2019m not under any enchantment, and I\u2019m a little hurt. Everybody else in the family has one. Four enchantments, please, and I\u2019ll pick.',
    wants: { type: 'Enchantment', count: 4 }, thanks: 'Oh, I feel dreadful! It\u2019s wonderful!', coins: 15 },
  { name: 'Eight Pockets', notice: 'I\u2019ve had a coat made with eight pockets, and there\u2019s nothing in any of them. Eight commons, please, any at all. I only want something to pat as I walk.',
    wants: { rarity: 'common', count: 8 }, thanks: 'Listen to that. Pat, pat. I sound like somebody with cards.', coins: 15 },
  { name: 'Something to Point At', notice: 'I give talks on {color} creatures, and so far I\u2019ve had to describe them. Three different ones, please. People keep asking what I mean by \u201csort of sideways.\u201d',
    wants: { anyColor: true, type: 'Creature', count: 3, different: true }, thanks: 'Now they can see for themselves. It IS sort of sideways.', coins: 15 },
  { name: 'Just the One', notice: 'I\u2019ve never owned a rare card. I once stood near one. Just one, please, I don\u2019t mind which, and I\u2019ll tell everybody that I pulled it myself.',
    wants: { rarity: 'rare', count: 1 }, thanks: 'I pulled it myself! ...You see? It works already.', coins: 15 },
]
