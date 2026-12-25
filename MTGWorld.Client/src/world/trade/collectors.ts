import type { Area, Site } from '../area.ts'

// Townsfolk who collect something, and swap for it: one of theirs for two or more of those. Which cards each is after, and what
// comes of a swap, is for the server to say (MTGWorld.Server/Shops/Collectors.cs, by the same keys); here is who they are.

export interface Collector {
  key: string
  name: string
  /** How they look: the trade in thousands and a number of their own, as with any of the townsfolk (people.ts). */
  variant: number
  size?: number
  /** What they are after, as in "She collects ...". */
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
  { key: 'ottoline', name: 'Ottoline Pike', variant: 5412, collects: 'Auras', hello: [
    ['Do you have any Auras? Nobody keeps Auras. I keep Auras.', 'I\u2019m told they\u2019re bad. They\u2019re not bad. They\u2019re trusting.'],
    ['You again! And your pockets look nice and flat, like enchantments.', 'I\u2019ve sorted them by what they get stuck to.'],
    ['There you are. I saved the good cushion. And the good cards.', 'I was just telling them about you. The Auras. Yes, I talk to them.'] ],
    thanks: ['It\u2019ll never be put on anything that dies again.', 'Welcome home, little one. Not you. The card.', 'I have just the page for it.'],
    tales: ['My first was a Holy Strength. I put it on a goose. We won eleven games.', 'The goose retired. I never found another creature I\u2019d trust with one.', 'So they stay in the folder, safe. Nobody can destroy a folder in response.', 'I did think about playing one, once. I had to sit down.', 'You know, if you ever fight something enormous, I might lend you one. Might.'],
    gift: 'This was the goose\u2019s favorite. Don\u2019t thank me. Thank the goose.' },
  { key: 'barnaby', name: 'Barnaby Crumb', variant: 217, size: 0.9, collects: 'cards that cost one mana', hello: [
    ['Got anything small? One mana. Not two. Two is where the trouble starts.', 'Everybody saves up for the big ones. I\u2019ve never saved up for anything.'],
    ['Quick! Before my second turn!', 'Anything small today? I made room. It didn\u2019t take much.'],
    ['My friend! I\u2019ve a tiny chair for you.', 'I baked you a very small cake. I ate it. It was one bite.'] ],
    thanks: ['One mana! And look at it go!', 'It\u2019s perfect. It\u2019s over before you know it.', 'That\u2019s supper. For the collection.'],
    tales: ['I\u2019m a baker. Rolls, never loaves.', 'My wife collects cards that cost eight. We met in the middle, at the cheese stall.', 'She\u2019s still waiting to play her first one. I\u2019ve finished forty games.', 'She did play it, last week! I was already asleep. I heard it was wonderful.', 'We\u2019re going to have a small party. I\u2019ll do the small, she\u2019ll do the party.'],
    gift: 'From the both of us. I chose it, she wrapped it. The wrapping took nine turns.' },
  { key: 'ignatz', name: 'Ignatz Volt', variant: 1530, collects: 'artifacts', hello: [
    ['Artifacts? Bring them close. Can you hear it ticking? No? Closer.', 'I don\u2019t hold with colors. Colors fade. Brass goes green, and that\u2019s character.'],
    ['Ah, hands with a card in them! Any cogs on it?', 'I\u2019ve oiled the folder since you last came. It was a mistake.'],
    ['Come in, mind the spring. The other spring.', 'I named one after you. It only works when it likes. No offense.'] ],
    thanks: ['It hums! They say that\u2019s me. It hums!', 'I\u2019ll have it apart by supper. On paper. Only on paper.', 'No mana symbols in the corner but plain ones. Lovely and quiet.'],
    tales: ['I trained as a clockmaker, but the clocks kept telling me what to do.', 'Then I met a Clockwork Beast. It winds down, you see. As one does.', 'I wind it every morning. It isn\u2019t in the rules. It isn\u2019t against them, either.', 'My eyebrows were an Obelisk of some sort. I don\u2019t want to talk about it.', 'I\u2019m building one of my own. It costs X. I don\u2019t know what X is. Nobody tells you.'],
    gift: 'I made the case for this myself. It only opens for friends, or if you drop it.' },
  { key: 'wilhelmina', name: 'Mrs. Wilhelmina Stopes', variant: 7604, size: 0.9, collects: 'cards whose names begin with S', hello: [
    ['S. I am doing S. I did R, and it took thirty years.', 'You haven\u2019t an S about you, have you? Sit straight. That was a hint.'],
    ['Splendid. Sit. Swap.', 'So soon? Superb.'],
    ['Sweet of you to stop by. Sorry. It spreads.', 'I have started to dream only in S. Snakes, mostly. Some soup.'] ],
    thanks: ['Superb. Straight into the sleeve.', 'That fills the space between Stone and Stream.', 'An S. A real S. Look at the curve on it.'],
    tales: ['My mother did A to H. She was very quick, and she never slept.', 'My aunt has the vowels. We don\u2019t visit.', 'When S is done there is T. I have heard things about T.', 'I once found a card that began with a number. I turned it face down and left the room.', 'If I don\u2019t reach Z, dear, somebody will have to. You have a tidy sort of face.'],
    gift: 'It doesn\u2019t begin with S. I can\u2019t have it in the house. Do take it, with my love.' },
  { key: 'dunk', name: 'Dunk', variant: 11842, size: 1.08, collects: 'red creatures', hello: [
    ['Red ones. The ones that run at people. You have some?', 'I like it when they\u2019re angry. Saves me doing it.'],
    ['It\u2019s you. Good. I was going to shout at a fence.', 'More angry little men?'],
    ['Friend! I didn\u2019t shout at anybody today. I waited for you.', 'They\u2019re all in here. Hold it. Feel it shake.'] ],
    thanks: ['HA. Look at his face. He hates it.', 'That one bit me. He stays.', 'Yes. He goes next to the other goblin. They\u2019ll fight. It\u2019s fine.'],
    tales: ['I\u2019m on the watch. All quiet. It\u2019s terrible.', 'My sergeant says count to ten. I got to four once. It was a good day.', 'I read them a story at night. The goblins like the bit where the wall falls over.', 'I tried a white card. It asked me how I was. I had to go and stand outside.', 'You\u2019re the only one who asks about the folder. The others just move away.'],
    gift: 'Here. I squashed the corner a bit. No I didn\u2019t. I was very careful. It took all night.' },
  { key: 'perpetua', name: 'Sister Perpetua', variant: 6318, collects: 'the undead, and worse', hello: [
    ['Zombies, specters, the odd vampire. They need looking after, poor things.', 'Somebody has to be nice to them. It\u2019s in the vows, if you read them sideways.'],
    ['Back from the dead! Oh, you were only away. Well, one hopes.', 'They\u2019ve been asking after you. In a low sort of moan.'],
    ['Come and see. The skeleton has nearly smiled.', 'You\u2019ve been so good to them. Would you like to be buried here? There\u2019s no hurry.'] ],
    thanks: ['There, there. No more graveyards.', 'I\u2019ll put it by the window. It doesn\u2019t like the window. But it\u2019s good for it.', 'Such cold little corners. We\u2019ll soon have them warm.'],
    tales: ['I keep the infirmary. Nobody ever comes back to say how it went. Except these.', 'The vampire is on beetroot. We don\u2019t talk about Tuesday.', 'I knit for them. Do you know how many holes a skeleton has? It\u2019s mostly sweater already.', 'The Drudge ones regenerate, you know. I\u2019ve had the same patient for twenty years.', 'People ask if I\u2019m afraid of the dark. My dear, I know everyone in it.'],
    gift: 'The zombies had a collection. Four coins, a button and this. They wanted you to have this.' },
  { key: 'hob', name: 'Old Hob Marrow', variant: 2077, size: 0.92, collects: 'creatures that cost five mana or more', hello: [
    ['Big ones. I want \u2019em big. I\u2019ve a barn standing empty.', 'If you can lift it, it\u2019s too small.'],
    ['Did you bring the cart? You\u2019ll want a cart.', 'Barn\u2019s half full. Other half\u2019s cross about it.'],
    ['Mind the tail. No, that one\u2019s painted on. That one isn\u2019t.', 'There\u2019s my friend. Stand back a bit, they get excited.'] ],
    thanks: ['Now that\u2019s an animal.', 'She\u2019ll eat us out of house. And house.', 'Look at the size of that art box.'],
    tales: ['I grow turnips. Everything round here eats turnips, and then looks at me.', 'Had a Craw Wurm in the lower field once. I still call it the field.', 'You don\u2019t cast the big ones. You wait, and they turn up. Like my brother-in-law.', 'My knees say rain. My wurm says turnips. Neither\u2019s ever been wrong.', 'When I go, I want the biggest one to have the hat.'],
    gift: 'Found this in the barn, under something. Something shifted for me. It\u2019s yours.' },
  { key: 'finch', name: 'Finch', variant: 8129, size: 0.78, collects: 'blue cards', hello: [
    ['Do you have any blue ones? I\u2019m making a sky.', 'I need more blue. It\u2019s for something. It\u2019s a secret. It\u2019s a sky.'],
    ['It\u2019s got a cloud in it now! And a Merfolk. He fell in.', 'Did you bring sky?'],
    ['Look up! No, there! I did that whole corner!', 'I told my mother you\u2019re my best friend. She said you\u2019re the one with the cards.'] ],
    thanks: ['That\u2019s a really good bit of sky.', 'That goes near the top, where nobody\u2019s been yet.', 'It says I can draw three! I can only draw birds.'],
    tales: ['It\u2019s on my ceiling. I can only reach when I stand on my sister.', 'My sister wants to do the sea. That\u2019s just the same thing but lying down.', 'At night I can\u2019t see it, but I know it\u2019s there. It isn\u2019t like the real one, that goes black.', 'My grandfather went up there, my mother says. So I left a gap to wave through.', 'It\u2019s nearly done! What do people do when they\u2019ve done a sky?'],
    gift: 'This isn\u2019t blue, so it can\u2019t go in. But it\u2019s my second favorite thing. You have it.' },
  { key: 'quill', name: 'Professor Quill', variant: 7955, collects: 'cards with \u201cof\u201d in the name', hello: [
    ['\u201cOf.\u201d The finest word there is. It means that something belongs. Have you any?', 'Swords to Plowshares, no. Wall of Swords, oh yes.'],
    ['The friend of the folder! You see? You\u2019ve one yourself.', 'I am up to chapter nine. It is about \u201cof.\u201d They all are.'],
    ['Come in, companion of my labors!', 'I have dedicated a footnote to you. It is a long one. It has a map.'] ],
    thanks: ['Of! Of! Listen to it. It\u2019s hardly there at all.', 'That one shall be cited.', 'Thank you. I mean that in the fullest sense of.'],
    tales: ['I was a professor of \u201cthe.\u201d It was a crowded field.', 'My rival holds that \u201cof\u201d is only a \u201cfrom\u201d with no ambition. We dueled. With cards. He had none with \u201cof\u201d in them. I wept for him.', 'The book will be called \u201cOf.\u201d The printer keeps asking of what.', 'It has sold one copy. The buyer thought there was more on the cover.', 'My rival bought it. He wrote to me. \u201cNot bad, of its kind.\u201d Of its kind!'],
    gift: 'A token of esteem. No. A token of friendship. I looked it up, and that\u2019s the one.' },
  { key: 'tam', name: 'Tam and Tom', variant: 8640, size: 0.8, collects: 'common creatures', hello: [
    ['We collect commons. I\u2019m Tam. Tom\u2019s doing the counting. Behind the well.', 'Rares are lonely. There\u2019s always another common to talk to.'],
    ['Tom says you came back. Tom said you would. I had the bet, so I\u2019m a coin down.', 'We\u2019ve got two hundred. Tom says two hundred and one. That\u2019s you, probably.'],
    ['You\u2019re common too now! It\u2019s the nicest thing we say.', 'Tom drew you a picture. He got shy and buried it.'] ],
    thanks: ['Thank you! Tom says thank you! That was me.', 'He\u2019s got the same face as our uncle. He\u2019s going at the front.', 'Another one for the crowd!'],
    tales: ['We\u2019re twins. Tom\u2019s the one you haven\u2019t seen.', 'We\u2019re going to line them all up along the road, the whole way to the sea.', 'We tried it once. It got windy. We met a lot of people that day, giving them back.', 'Somebody offered us a rare for all of them. Tom laughed so much that he nearly came out.', 'Tom says to tell you there is a Tom. People wonder. There is.'],
    gift: 'This is from Tom. He says it isn\u2019t common at all, and neither are you, he just didn\u2019t want to make a fuss.' },
  { key: 'lacrima', name: 'Madame Lacrima', variant: 5871, collects: 'cards that have been through something', hello: [
    ['Not that one. It\u2019s spotless. What has it ever felt?', 'Creases. Stains. A corner that has known sorrow. Bring me those.'],
    ['You look tired. It suits you. What have you brought that is worse?', 'I pressed a rose in the folder. It looks better than the folder.'],
    ['Darling. Sit in the draft with me.', 'I had a good day on Monday. It passed.'] ],
    thanks: ['Oh, the poor thing. It\u2019s wonderful.', 'Somebody wept on this. Or it was soup. One can weep into soup.', 'Look at that crease. It\u2019s practically an opera.'],
    tales: ['I was married to a man who kept his cards in sleeves. I never knew what he was thinking.', 'I left him for a deck without a rubber band. It was free. It was everywhere.', 'I played for a crown once, and lost to a man who said \u201cGood game.\u201d It wasn\u2019t. For either of us.', 'I still have the card he beat me with. I sat on it for a year.', 'You make me almost cheerful. Don\u2019t tell anyone. I have a name to keep.'],
    gift: 'It is mint. It shines. I can\u2019t bear to look at it. Take it away, and be happy, if you must.' },
  { key: 'sprig', name: 'Granny Sprig', variant: 7288, size: 0.86, collects: 'green cards', hello: [
    ['Anything green, dearie? I\u2019m pressing them. Like flowers.', 'I water mine. They tell me not to. Look how they\u2019ve come on.'],
    ['Come in out of the sun. Or stay in it, it\u2019s good for you, you\u2019ll grow.', 'The elves have been asking when you\u2019d come. Well. I have.'],
    ['There\u2019s my seedling! You\u2019ve shot up.', 'I\u2019ve named a fern for you. It\u2019s doing better than the last one.'] ],
    thanks: ['In you go, between the ferns.', 'Smell that. That\u2019s a Forest, that is.', 'It wants a bit of sun and a bit of quiet. Don\u2019t we all.'],
    tales: ['I had forty acres and a bear. Now I\u2019ve a window box and a picture of a bear.', 'The bear writes. Well, he scratches. I know what he means.', 'My sister pulls weeds. We were never close.', 'I\u2019ve a cutting from the first Llanowar Elf there ever was. It mostly makes tea.', 'You plant a thing, you wait, and one morning somebody\u2019s sitting beside you. That\u2019s all I know.'],
    gift: 'This one flowered. They do, if you leave them be. You take it, before the snails find out.' },
]

/** Counted by how near they are to where the player began, the towns that have one, in the order of the cast. */
const NTH = [1, 3, 5, 8, 11, 14, 18, 22, 26, 31, 36, 41]

/** Who collects in a town, if anyone does. They live there for good. */
export function collectorOf(world: Area, home: { x: number; y: number }, town: Site): Collector | null {
  const far = (s: Site) => Math.hypot(s.x - home.x, s.y - home.y), nth = world.sites.filter(s => s.kind === 'town').sort((a, b) => far(a) - far(b) || a.id - b.id).findIndex(s => s.id === town.id)
  return COLLECTORS[NTH.indexOf(nth)] ?? null
}
