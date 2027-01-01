import type { Area, Site } from '../area.ts'
import { known } from '../crowd.ts'

// Townsfolk who collect something, and swap for it: one of theirs for two or more of those. Which cards each is after, and what
// comes of a swap, is for the server to say (MTGWorld.Server/Shops/Collectors.cs, by the same keys); here is who they are.

export interface Collector {
  key: string
  name: string
  /** Who they are, and how they look, as with any of the townsfolk (crowd.ts). */
  variant: number
  size?: number
  /** What they are after, as in "Otto Pike collects ...". */
  collects: string
  /** What they call out to a stranger, to somebody they know, and to a friend. */
  hello: [string[], string[], string[]]
  thanks: string[]
  /** What they tell of themselves after the first swap, the second, the third and so on: one gets to know them. */
  tales: string[]
  /** As they give a friend something, after the fifth. */
  gift: string
}

/** After how many swaps one is an acquaintance and a friend; how few and how many cards one gives; and which share of their card's worth is enough. The server holds to the same (Collectors). */
export const MET = 2, FRIEND = 5, FEWEST = 2, MOST = 4, ENOUGH = 0.95
export const levelOf = (swaps: number): 0 | 1 | 2 => (swaps < MET ? 0 : swaps < FRIEND ? 1 : 2)

export const COLLECTORS: Collector[] = [
  { key: 'otto', name: 'Otto Pike', variant: known('white', 'm', 'young', 5412), collects: 'Auras', hello: [
    ['I collect Auras. Nobody else does. Bring me two or more, and you can pick a card out of my folder.', 'People say Auras are bad cards, because you lose two cards when the creature dies. I feel sorry for them. Have you any to swap?'],
    ['You again! Did you bring me any Auras?', 'I\u2019ve sorted my Auras by which creature I\u2019d put them on. There\u2019s room for yours.'],
    ['There you are. I saved you the good cushion, and some good cards to swap.', 'I was just telling my Auras about you. Yes, I talk to them.'] ],
    thanks: ['Thank you! With me it\u2019ll never be put on a creature that dies again.', 'Welcome home, little one. Not you. The card.', 'I have just the page for it.'],
    tales: ['My first was a Holy Strength. I put it on a goose. We won eleven games.', 'The goose retired. I never found another creature I\u2019d trust with an Aura.', 'So my Auras stay in the folder, where nothing can kill them.', 'I nearly played an Aura again last year. I got so nervous that I had to sit down.', 'If you ever have to fight something enormous, I might lend you an Aura. Might.'],
    gift: 'I want you to have this card. It was my goose\u2019s favorite. Thank the goose.' },
  { key: 'barnaby', name: 'Barnaby Crumb', variant: known('black', 'm', 'young', 217), size: 0.9, collects: 'cards that cost one mana', hello: [
    ['I collect cards that cost one mana. Not two. Got any to swap?', 'Everybody wants expensive spells. I want the ones that cost a single mana. Bring me two, and pick something from my folder.'],
    ['You again! Any more one-mana cards for me? Quick, before my second turn!', 'Any one-mana cards today? I\u2019ve made room in the folder.'],
    ['My friend! Sit down. What have you got for one mana?', 'I baked you a very small cake. I ate it. It was one bite.'] ],
    thanks: ['One mana! And look at it go!', 'It\u2019s perfect. It\u2019s over before you know it.', 'Another small one for the folder. Thank you!'],
    tales: ['I\u2019m a baker. I bake rolls, never loaves. I like small things that are quickly done.', 'My wife collects cards that cost eight. We met in the middle, at the cheese stall.', 'My wife is still waiting to cast her first eight-mana card. I\u2019ve finished forty games.', 'My wife cast her big one last week! I was already asleep. I heard it was wonderful.', 'My wife and I are giving a party. A small one, with an enormous cake.'],
    gift: 'This is a present from my wife and me. I chose the card, she wrapped it.' },
  { key: 'ignatz', name: 'Ignatz Volt', variant: known('white', 'm', 'young', 1530), collects: 'artifacts', hello: [
    ['I collect artifacts. Have you any? Bring me two, and you can pick a card from my folder.', 'White, blue, black, red, green: not for me. I swap for artifacts, and nothing else.'],
    ['Ah, it\u2019s you! Any artifacts with you today?', 'I oiled the folder since you last came. That was a mistake. The cards are fine, though.'],
    ['Come in, my friend! Mind the spring on the floor. What have you brought me?', 'I built a little machine and named it after you. It only works when it likes. No offense.'] ],
    thanks: ['An artifact! Lovely. Listen, it hums! People say that\u2019s me.', 'I\u2019ll have it apart by supper. On paper. Only on paper.', 'No color in its cost at all. That\u2019s how I like them. Thank you.'],
    tales: ['I trained as a clockmaker, but the clocks kept telling me what to do.', 'Then I met a Clockwork Beast. It gets a little weaker every time it fights, and you have to wind it up.', 'So now I wind up the Clockwork Beast every morning. It has started to follow me about.', 'I had eyebrows until I took an old obelisk apart. I don\u2019t want to talk about it.', 'I\u2019m building one of my own. It costs X. I don\u2019t know what X is. Nobody tells you.'],
    gift: 'This card is for you. I made the box for it myself. It opens for friends, or if you drop it.' },
  { key: 'wilhelm', name: 'Mr. Wilhelm Stopes', variant: known('white', 'm', 'middle', 5604), size: 0.95, collects: 'cards whose names begin with S', hello: [
    ['I collect cards by the alphabet, and I have got to S. R took me three years.', 'Have you any cards whose names begin with S? I would swap you one of mine for two.'],
    ['Splendid, it\u2019s you. Sit. Swap. Have you more cards that begin with S?', 'Back so soon? Superb. I am still looking for cards that begin with S.'],
    ['Sweet of you to stop by. Sorry. It spreads.', 'I have started to dream only of things with an S. Snakes, mostly. Some soup.'] ],
    thanks: ['Superb. Straight into the sleeve.', 'That fills the space between Stone and Stream.', 'An S. A real S. Look at the curve on it.'],
    tales: ['My mother collected A to H. I have been at it since I. It runs in the family.', 'My aunt says she has all the vowels. We don\u2019t speak to my aunt.', 'When I have done S, there is T. Everything that begins with \u201cThe\u201d is in T. I may need help.', 'I once found a card that began with a number. I turned it face down and left the room.', 'If I don\u2019t reach Z, somebody will have to do it for me. I thought of you.'],
    gift: 'This card doesn\u2019t begin with S, so I can\u2019t keep it. Do take it, with my compliments.' },
  { key: 'dunk', name: 'Dunk', variant: known('white', 'm', 'young', 11842), size: 1.08, collects: 'red creatures', hello: [
    ['I collect red creatures. Goblins, orcs, ogres. You have some to swap?', 'Bring me two red creatures or more. Then pick a card from my folder. No tricks.'],
    ['It\u2019s you. Good. I was bored. Any red creatures?', 'Any more red creatures for me? The angrier the better.'],
    ['Friend! I didn\u2019t shout at anybody today. I waited for you.', 'All my red creatures are in this folder. Hold it. Feel it shake.'] ],
    thanks: ['HA. Look at the face on that one. He hates it here.', 'That one looks as if he bites. He stays with me.', 'Yes. I\u2019ll put him next to the biggest goblin. They\u2019ll fight. It\u2019s fine.'],
    tales: ['I\u2019m a guard on the town watch. Nothing ever happens. It\u2019s terrible.', 'My sergeant says to count to ten when I\u2019m angry. I got to four once. It was a good day.', 'I read to my cards at night. The goblins like the story where the wall falls over.', 'I tried a white card. It asked me how I was. I had to go and stand outside.', 'You\u2019re the only one who asks about my folder. Other people just move away.'],
    gift: 'Here. This card is a present. I was very careful not to squash the corners.' },
  { key: 'anselm', name: 'Brother Anselm', variant: known('white', 'm', 'young', 6318), collects: 'the undead, and worse', hello: [
    ['I collect the undead. Zombies, specters, the odd vampire. Have you any that need a home?', 'Somebody has to be nice to zombies. Bring me two of the undead, and you may pick a card from my folder.'],
    ['There you are again! Have you brought me any zombies, or something worse?', 'My zombies have been asking after you. In a low sort of moan.'],
    ['Come and see my cards. The skeleton has nearly smiled.', 'You\u2019ve been so good to my zombies. I\u2019ll keep a nice grave free for you. There\u2019s no hurry.'] ],
    thanks: ['There, there. No more graveyards.', 'I\u2019ll put it by the window. It doesn\u2019t like the window. But it\u2019s good for it.', 'Such cold little corners. We\u2019ll soon have them warm.'],
    tales: ['I keep the infirmary here. Patients never come back to say how it went. Except the zombies.', 'I have the vampire on beetroot juice now. It\u2019s the right color, and he is trying so hard.', 'I knit sweaters for my skeletons. They feel the cold so. They haven\u2019t anything else to feel it with.', 'Drudge Skeletons grow back, you know. I\u2019ve had the same patient since I started.', 'People ask if I\u2019m afraid of the dark. Not at all. I know everyone in it.'],
    gift: 'My zombies wanted you to have a present. It was this card or an ear. I said the card.' },
  { key: 'hob', name: 'Hob Marrow', variant: known('white', 'm', 'middle', 2077), size: 0.92, collects: 'creatures that cost five mana or more', hello: [
    ['I collect big creatures. Five mana or more. I\u2019ve a whole barn for them.', 'Got any creatures that cost five mana or more? I\u2019ll swap you something for two of them.'],
    ['You again! Did you bring me any more big creatures?', 'My barn\u2019s only half full. There\u2019s room for more big creatures.'],
    ['Come in, friend. What have you got that\u2019s bigger than a cow?', 'There\u2019s my friend! The big ones have been quiet without you.'] ],
    thanks: ['Now that\u2019s an animal.', 'She\u2019ll eat a lot of turnips, this one. Thank you.', 'Look at the size of that art box.'],
    tales: ['I\u2019m a farmer. I grow turnips. You need a lot of turnips to keep a wurm.', 'I had a Craw Wurm in the lower field once. It\u2019s a pond now.', 'With a big creature you wait and wait, and then it\u2019s suddenly there and it\u2019s hungry. Like my brother-in-law.', 'My knees tell me when it\u2019ll rain. My wurm tells me when it\u2019s dinner time. Neither\u2019s ever been wrong.', 'When I\u2019m gone, my biggest creature gets the farm. It\u2019s lying on most of it already.'],
    gift: 'I found this card in the barn, under something large. It\u2019s yours. A present.' },
  { key: 'finch', name: 'Finch', variant: known('asian', 'm', 'teen', 8129), size: 0.91, collects: 'blue cards', hello: [
    ['Do you have any blue cards? I\u2019m sticking them on my ceiling, to make a sky!', 'I swap for blue cards. Any blue cards! I need them for my sky.'],
    ['My sky\u2019s got a cloud in it now! Did you bring more blue cards?', 'Did you bring me any blue cards? There\u2019s still a hole over the bed.'],
    ['You\u2019re here! The whole corner over the window is done! It\u2019s all your blue cards!', 'I told my mother you\u2019re my best friend. She said you\u2019re the one with the cards.'] ],
    thanks: ['That\u2019s a really good bit of sky.', 'That goes near the top, where nobody\u2019s been yet.', 'It says \u201cdraw three cards\u201d on this one! I can only draw birds.'],
    tales: ['My sky is on the ceiling over my bed. I can only reach it when I stand on my sister.', 'My sister wants to make a sea on the floor. That\u2019s just a sky lying down.', 'At night the real sky goes black. Mine stays blue. I check with a candle.', 'My mother says my grandfather is up in the sky now. So I left a gap in mine, to wave through.', 'It\u2019s nearly done! What do people do when they\u2019ve done a sky?'],
    gift: 'This isn\u2019t blue, so it can\u2019t go in. But it\u2019s my second favorite thing. You have it.' },
  { key: 'quill', name: 'Professor Quill', variant: known('white', 'm', 'middle', 5955), collects: 'cards with \u201cof\u201d in the name', hello: [
    ['I collect cards with \u201cof\u201d in the name. Wall of Swords, for instance. Have you any?', 'I am writing a book about the word \u201cof.\u201d I swap for any card that has it: Wall of Fire, Circle of Protection, Lord of Atlantis.'],
    ['Ah, a friend of the folder! Have you found me any more cards with \u201cof\u201d in the name?', 'I am up to chapter nine of my book. It is about \u201cof.\u201d So were the other eight.'],
    ['Come in, companion of my labors!', 'I have put you in a footnote of my book. It is a long footnote. It has a map.'] ],
    thanks: ['There it is, in the middle: \u201cof\u201d! Such a small word, and it holds the whole name up.', 'That one shall be cited.', 'Thank you. I mean that in the fullest sense of.'],
    tales: ['I used to study the word \u201cthe.\u201d Too many others did. So I moved to \u201cof.\u201d', 'I have a rival, who says \u201cfrom\u201d is the better word. We dueled over it. He had very few cards with \u201cfrom\u201d in the name.', 'My book will be called \u201cOf.\u201d The printer keeps asking me, \u201cOf what?\u201d', 'My book is out! It has sold one copy.', 'It was my rival who bought the book. He wrote me a letter: \u201cNot bad, of its kind.\u201d OF its kind! He has come round!'],
    gift: 'Please take this card, as a token of friendship. You see? I could not have said it without \u201cof.\u201d' },
  { key: 'tam', name: 'Tam and Tom', variant: known('white', 'm', 'teen', 8640), size: 0.92, collects: 'common creatures', hello: [
    ['I\u2019m Tam. My twin brother Tom and I collect common creatures. Tom\u2019s shy. He\u2019s hiding.', 'Everybody else wants rares. We want common creatures, as many as we can get. Two of yours for one of ours?'],
    ['You came back! Tom bet me a coin that you would. Have you got more commons for us?', 'We\u2019ve got two hundred common creatures now. Have you got any more?'],
    ['It\u2019s our best friend! Tom says so too, from behind the well.', 'Tom drew you a picture. Then he got shy and buried it. Have you got any commons?'] ],
    thanks: ['Thank you! Tom says thank you! That was me.', 'This one looks just like our uncle. It\u2019s going at the front!', 'Another one for the crowd!'],
    tales: ['Tom and I are twins. You haven\u2019t seen him yet. He looks like me, but behind something.', 'We\u2019re going to line all our commons up along the road, the whole way to the sea.', 'We tried lining our cards up along the road. Then it got windy. People were very nice about bringing them back.', 'A man offered us one rare for all our commons. Tom laughed so much that he nearly came out.', 'Some people think I made Tom up. Tom says to tell you that I didn\u2019t.'],
    gift: 'This card is a present from Tom. It isn\u2019t a common one. He says neither are you.' },
  { key: 'lacrima', name: 'Madame Lacrima', variant: known('hispanic', 'f', 'middle', 5873), collects: 'cards that have been through something', hello: [
    ['I collect worn cards. Creased ones, stained ones. A clean card has no story to tell.', 'Have you any cards that are badly worn? Don\u2019t throw them away. Swap them with me.'],
    ['You again. Have you brought me any poor, battered cards?', 'I have been looking at my creased cards all day. It was lovely. I cried twice. Have you more?'],
    ['Darling. Sit with me, and show me your most ruined cards.', 'I had a good day on Monday. It passed.'] ],
    thanks: ['Oh, the poor thing. It\u2019s wonderful.', 'Somebody wept on this card. Or it was soup. Thank you, either way.', 'Look at that crease. It\u2019s practically an opera.'],
    tales: ['I was married to a man who kept his cards in sleeves. I never knew what he was thinking.', 'I left my husband, sleeves and all. He sold my cards. That is why I buy other people\u2019s sad ones.', 'I played in the final of a great tournament once, and lost. The man said \u201cGood game.\u201d It was not a good game.', 'I still have the card that beat me in that final. I sat on it for a year. It is very worn now.', 'You make me almost cheerful. Don\u2019t tell anyone. I have a name to keep.'],
    gift: 'This card is spotless. I can\u2019t bear to look at it. Take it as a present, and be happy, if you must.' },
  { key: 'sprig', name: 'Grandpa Sprig', variant: known('white', 'm', 'old', 7288), size: 0.9, collects: 'green cards', hello: [
    ['I collect green cards, friend. Have you any? I press them in this folder, like flowers.', 'I swap for green cards. Bring me two, and pick something you like out of my folder.'],
    ['Hello again, friend. Have you any more green cards for me?', 'I\u2019ve been hoping you\u2019d come. Any green cards today?'],
    ['There\u2019s my favorite visitor! Have you eaten? Have you any green cards?', 'I\u2019ve named a fern for you. It\u2019s doing better than the last one.'] ],
    thanks: ['Thank you! In it goes, between two ferns.', 'Oh, that\u2019s a good green one. I can nearly smell the moss.', 'I\u2019ll put it by the window. It wants a bit of sun, like the rest of us.'],
    tales: ['I had forty acres and a bear. Now I\u2019ve a window box and a picture of a bear.', 'My old bear still sends me letters. They\u2019re mostly scratches, but I know what he means.', 'My sister pulls up weeds for a living. I haven\u2019t forgiven her.', 'A Llanowar Elf taught me gardening. Put it somewhere sunny, he said, and leave it be. That was the whole lesson.', 'I used to talk only to my plants. Now you come by. I like that better, but don\u2019t tell the ferns.'],
    gift: 'This one\u2019s a present, friend. It\u2019s the best card in my garden. Take it before the snails get it.' },
]

/** Counted by how near they are to where the player began, the towns that have one, in the order of the cast. */
const NTH = [1, 3, 5, 8, 11, 14, 18, 22, 26, 31, 36, 41]

/** Who collects in a town, if anyone does. They live there for good. */
export function collectorOf(world: Area, home: { x: number; y: number }, town: Site): Collector | null {
  const far = (s: Site) => Math.hypot(s.x - home.x, s.y - home.y), nth = world.sites.filter(s => s.kind === 'town').sort((a, b) => far(a) - far(b) || a.id - b.id).findIndex(s => s.id === town.id)
  return COLLECTORS[NTH.indexOf(nth)] ?? null
}
