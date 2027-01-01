import type { SetName } from '../mobs.ts'

// What people think of each set: two lines from those who love it, and two from those who don't. Who is which is settled for good
// by facts.ts. All of it is so of the cards themselves, as whoever hears it may open a pack a minute later.

export interface Verdict { for: readonly [string, string]; against: readonly [string, string] }

export const VERDICTS: Record<SetName, Verdict> = {
  'Alpha': {
    for: ['I love these Alpha cards. There are dragons, angels and giants, and every one of them has its own picture.', 'Have you seen the Black Lotus from Alpha? It gives three mana for nothing. I’d put it in every deck I own.'],
    against: ['Some cards in Alpha are far better than others. I’ve got a Healing Salve, and my neighbor has an Ancestral Recall.', 'Half the rares in Alpha are strange. Somebody opened a pack hoping for a dragon, and got a Lich.'],
  },
  'Arabian Nights': {
    for: ['Arabian Nights is wonderful. It has genies, a flying carpet and Aladdin, all straight out of the old stories.', 'I opened a Juzám Djinn from Arabian Nights! It’s five power for four mana, and I don’t mind the one damage each turn.'],
    against: ['Arabian Nights is all sand. There’s a desert that hurts you for attacking, and a camel to go with it.', 'Arabian Nights is a tiny set, and the good cards are hard to find. I keep opening the same camel.'],
  },
  'Antiquities': {
    for: ['Antiquities is a whole set about machines! Mishra’s Factory is a land that gets up and fights.', 'I like that Antiquities tells a story. Two brothers, Urza and Mishra, fight over old machines, and it’s all there on the cards.'],
    against: ['Nearly everything in Antiquities is an artifact, or breaks artifacts. If you don’t like machines, there’s little in it for you.', 'I faced the three Urza lands from Antiquities yesterday. My opponent had seven mana, and I had three.'],
  },
  'Legends': {
    for: ['Legends has famous heroes on its cards, and some of them are two or three colors at once. I’d never seen a gold card before!', 'The Elder Dragons in Legends are the biggest dragons yet. I’ve built my whole deck around Nicol Bolas.'],
    against: ['The heroes in Legends cost so much mana. I had Jasmine Boreal in my hand all game, and she can’t do anything but fight.', 'Legends has a card called The Abyss. It destroys one of my creatures every turn, and I only play creatures.'],
  },
  'The Dark': {
    for: ['The Dark is my kind of set. Ball Lightning hits for six, and then it’s gone.', 'I like how gloomy The Dark is. Even the cards that help you ask for something in return.'],
    against: ['I don’t care for The Dark. Most of its creatures are small, and a lot of them hurt whoever plays them.', 'My children had bad dreams after they looked at The Dark. It has a Bog Imp and a Frankenstein’s Monster.'],
  },
  'Fallen Empires': {
    for: ['Fallen Empires is good fun. The Thallids grow little Saprolings, and after a while you have an army of mushrooms.', 'I bought Fallen Empires for the Goblin Grenade. You throw a goblin, and it does five damage.'],
    against: ['The shops can’t get rid of Fallen Empires. They printed so much of it that people are using it to level tables.', 'Everything in Fallen Empires is tiny, and half of it is about counting counters. I ran out of beans.'],
  },
  'Ice Age': {
    for: ['Ice Age is a big set, with plenty in it for everybody. Swords to Plowshares is back, and so is Dark Ritual.', 'You must try Necropotence from Ice Age. You pay life and get cards, and I’ve never had so many cards.'],
    against: ['Ice Age makes me pay for my creatures again every turn. They call it cumulative upkeep. I call it rent.', 'All these snow-covered lands in Ice Age do the same as the ones I have, and they’re harder to see on a white table.'],
  },
  'Homelands': {
    for: ['I’ll say it, I like Homelands. It has vampires, a village and minotaurs, and somebody cared about every one of them.', 'Homelands has Merchant Scroll, which finds you any blue instant. That one card is worth the pack.'],
    against: ['Homelands is the weakest set I’ve seen. I opened four packs, and not one card went into my deck.', 'My uncle bought a whole box of Homelands. He says he likes the pictures. We don’t talk about it.'],
  },
  'Alliances': {
    for: ['In Alliances you can play some cards without paying any mana. You put another card away instead, and nobody sees it coming.', 'I got a Force of Will from Alliances! It counters a spell even when I have no lands untapped.'],
    against: ['I tapped all my opponent’s lands, and they countered my spell anyway. That’s Alliances for you. I went home early.', 'I still don’t trust the free spells in Alliances. My mother always said that nothing is free.'],
  },
  'Mirage': {
    for: ['Mirage is a proper jungle. It has lions, dragons and a whole crash of rhinos.', 'The flanking knights in Mirage are lovely. If a creature without flanking blocks one, it gets smaller.'],
    against: ['Some creatures in Mirage fade in and out. I blocked with Teferi’s Drake, except it wasn’t there that turn.', 'A lot of Mirage is big, slow and expensive. I had lost before I could cast my Crash of Rhinos.'],
  },
  'Visions': {
    for: ['The creatures in Visions do something the moment they come down. Nekrataal destroys one of theirs, and then it stays and fights.', 'I’m saving up for a Vampiric Tutor from Visions. It costs one mana, and it finds any card at all.'],
    against: ['In Visions, some lands are better than two of mine put together. That can’t be fair to people who grow turnips.', 'Visions is all surprises. I like to know what’s going to happen, and with these cards I never do.'],
  },
  'Weatherlight': {
    for: ['Weatherlight tells the story of a flying ship and its crew. The captain is called Gerrard, and you can follow him from card to card.', 'I like Weatherlight because the graveyard matters in it. What I’ve lost still helps me.'],
    against: ['Weatherlight wants me to keep my graveyard in the right order. I can’t keep my kitchen in the right order.', 'Everybody talks about the flying ship in Weatherlight. The cards themselves are mostly odd, and hard to build a deck from.'],
  },
  'Tempest': {
    for: ['Tempest has slivers! Each of them shares what it can do with all the others, so ten of them are a nightmare.', 'You can pay extra for some spells in Tempest and get them back into your hand. It’s called buyback, and I love it.'],
    against: ['The creatures with shadow in Tempest can’t be blocked by mine at all. I just sit there and lose.', 'I played against Tempest’s Capsize last night. They took back one of my lands every turn, for the whole evening.'],
  },
  'Stronghold': {
    for: ['The spikes in Stronghold can hand their strength to other creatures. My smallest one ended up the biggest on the table.', 'Stronghold has Sliver Queen, who is all five colors and makes more slivers. I’m building a deck for her.'],
    against: ['Stronghold is a small set, and too much of it is slivers and spikes. If you don’t want either, save your coins.', 'Stronghold has a card called Ensnaring Bridge. It stopped all of my big creatures from attacking.'],
  },
  'Exodus': {
    for: ['Exodus is kind to whoever is losing. Oath of Druids gives you a creature for nothing if the other side has more.', 'I found a Survival of the Fittest in Exodus. It swaps one creature in my hand for any other in my deck.'],
    against: ['In Exodus, some cards are only good if I’m behind. So I have to be losing before I can start winning.', 'Exodus has a Hatred in it. My opponent paid nearly all their life for one attack, and it worked.'],
  },
  "Urza's Saga": {
    for: ['Urza’s Saga is the strongest set I’ve ever seen. People are winning on their third turn with it.', 'I like cycling in Urza’s Saga. If I don’t need a card, I pay two mana and draw another one.'],
    against: ['Urza’s Saga is too strong. I lost to Tolarian Academy yesterday before I’d played my second creature.', 'You need to buy Urza’s Saga to keep up now. My old deck is a good deck, and it hasn’t won since.'],
  },
  "Urza's Legacy": {
    for: ['Urza’s Legacy has spells that untap your lands when you cast them, so they cost nothing at all in the end.', 'I like the echo creatures in Urza’s Legacy. They come down early, and you pay for them a second time a turn later.'],
    against: ['Somebody in Urza’s Legacy thought of Memory Jar. Seven new cards each, every time, and I have to watch.', 'I forgot to pay the echo on my creature from Urza’s Legacy, and I had to put it in the graveyard.'],
  },
  "Urza's Destiny": {
    for: ['Urza’s Destiny is where the story of Urza goes on, and the cards are clever. I love Yavimaya Elder.', 'I’m looking for a Masticore from Urza’s Destiny. It’s a hard creature to beat, if you can feed it a card each turn.'],
    against: ['That’s the third set in a row about Urza. Urza’s Destiny could have been about anybody else.', 'Urza’s Destiny has Treachery. It took my best creature, and it gave them their mana back as well.'],
  },
  'Mercadian Masques': {
    for: ['The rebels in Mercadian Masques call each other out of the deck. You play one, and soon there are five.', 'You can pay for spells in Mercadian Masques with something other than mana. I paid four life for a Snuff Out, and no mana at all.'],
    against: ['After all those strong Urza cards, Mercadian Masques is a letdown. Most of it is just slow.', 'I’ve had enough of the rebels in Mercadian Masques. Everybody plays them, and they all search their deck while I wait.'],
  },
  'Nemesis': {
    for: ['The fading creatures in Nemesis are cheap and huge. Blastoderm hits for five, and nobody can target it.', 'Nemesis has Parallax Wave, which makes creatures go away and come back. I’ve found a dozen uses for it already.'],
    against: ['I paid good coins for a Blastoderm from Nemesis, and after three turns it was gone. That’s how fading works.', 'Nemesis made the rebels even stronger. As if there weren’t enough rebels about.'],
  },
  'Prophecy': {
    for: ['People laugh at Prophecy, but look at Avatar of Woe. Once ten creatures lie in the graveyards, she costs two mana.', 'I think Prophecy makes you think. Do I use my lands, or do I leave them untapped?'],
    against: ['Prophecy is dull. Half the cards let the other player pay to stop them, so nothing ever happens.', 'I read every card in Prophecy twice, and I still couldn’t find one that I wanted.'],
  },
  'Invasion': {
    for: ['Invasion is all about playing many colors at once. My deck has four of them now, and it even works!', 'The kicker cards in Invasion are good early and better late. You pay more, and you get more.'],
    against: ['I’ve played one color all my life. Now Invasion comes along, and everybody needs five kinds of land.', 'Invasion prints two spells on one card, side by side. I have to turn my head to read them.'],
  },
  'Planeshift': {
    for: ['Planeshift has Flametongue Kavu. It comes down, does four damage to a creature, and then you have a creature too.', 'The new dragons in Planeshift each have a lair. You take a land back, and get one that makes three colors.'],
    against: ['Planeshift asks me to pick my own creatures up again. It’s called gating, and it does my back no good.', 'Everybody plays Flametongue Kavu since Planeshift. I’ve stopped bringing any creature I’m fond of.'],
  },
  'Apocalypse': {
    for: ['Apocalypse is for colors that never got along. Now white plays with black, and red plays with blue.', 'Have you seen Pernicious Deed from Apocalypse? You choose how much it clears off the table.'],
    against: ['Apocalypse mixes colors that shouldn’t be mixed. My gran would’ve sent those cards back.', 'My opponent played Vindicate from Apocalypse on turn three. It destroys anything, and it destroyed my land.'],
  },
  'Odyssey': {
    for: ['With flashback in Odyssey you can cast a spell from your graveyard. So every one of those cards is two cards.', 'In Odyssey, you want a full graveyard. With seven cards in there, a lot of the creatures get better.'],
    against: ['I opened Odyssey, and there were squirrels. Somebody played a Squirrel Nest, and it makes another one every turn.', 'In Odyssey, people throw their own cards away and are glad about it. I was brought up not to waste anything.'],
  },
  'Torment': {
    for: ['Torment is the set for whoever loves black. There’s more of it than of any other color.', 'My favorite in Torment is Cabal Coffers. If all your lands are Swamps, it gives you more mana than you can spend.'],
    against: ['I play white, and Torment hardly has any white cards in it. They might have warned us.', 'Torment is grim from the first card to the last. There’s nightmares, and there’s madness. It’s printed on the cards!'],
  },
  'Judgment': {
    for: ['Judgment makes up for Torment. This time it’s green and white that get the most cards.', 'The wishes in Judgment fetch a card from outside the game. I’ve never seen anything like it.'],
    against: ['Judgment has very little for whoever plays black. They’ve had their turn, I suppose.', 'I lost to a Phantom Centaur from Judgment. Every time I hurt it, it only lost a counter.'],
  },
  'Onslaught': {
    for: ['Onslaught is made for tribes. Goblins help goblins and elves help elves, so I play nothing but elves.', 'In Onslaught you can play some creatures face down, and nobody knows what they are. I love their faces when I turn one up.'],
    against: ['I don’t trust these face-down creatures in Onslaught. I blocked one, and it turned out to be enormous.', 'Everybody I meet since Onslaught plays goblins. I liked it better when people had different decks.'],
  },
  'Legions': {
    for: ['Every single card in Legions is a creature. If you like creatures, there’s nothing better.', 'Legions brought the slivers back! I’ve been keeping my old ones in a box for years.'],
    against: ['Legions is nothing but creatures. Where are the spells? I opened three packs, and not one.', 'Akroma from Legions flies, tramples and can’t be stopped by black or red. I play black and red.'],
  },
  'Scourge': {
    for: ['Scourge is full of dragons, and of cards that help dragons. I’ve been waiting for this one.', 'With storm in Scourge, a spell is copied once for every spell before it. I cast nine, and then I won.'],
    against: ['Somebody played ten small spells in a row, and then a storm card from Scourge. I never got a turn.', 'Everything good in Scourge costs six mana or more. My games are over by then.'],
  },
  'Mirrodin': {
    for: ['Mirrodin is a world of metal, and half of its cards are artifacts. Frogmite gets cheaper with each artifact I have, and sometimes it’s free.', 'I love the equipment in Mirrodin. When the cat with my Bonesplitter dies, the axe stays, and I hand it to the next cat.'],
    against: ['Everybody plays affinity since Mirrodin. They tap two lands, and there’s a whole army of metal on the table.', 'Somebody used a Mindslaver from Mirrodin on me. They played my turn for me, as badly as they could, and enjoyed it.'],
  },
  'Darksteel': {
    for: ['Some things in Darksteel can’t be destroyed at all. I cast Wrath of God, and my Darksteel Gargoyle didn’t even look up.', 'I like modular in Darksteel. When one of my Arcbound creatures dies, it hands its counters on to another, so nothing is wasted.'],
    against: ['Skullclamp from Darksteel costs one mana, and it draws two cards whenever the creature wearing it dies. Every deck I meet has it, and I’m sick of it.', 'My opponent got a Darksteel Colossus onto the table. It has eleven power, it tramples, and I can’t destroy it.'],
  },
  'Fifth Dawn': {
    for: ['With sunburst in Fifth Dawn, a card gets better for every color of mana you pay with. My Skyreach Manta is a five-five, and it flies!', 'Eternal Witness from Fifth Dawn gives me back any card in my graveyard. I’ve never been so glad to have lost something.'],
    against: ['Fifth Dawn wants me to pay in five colors. I play only one, so my Suntouched Myr comes down with a single counter.', 'I thought the artifact decks were strong enough, and then Fifth Dawn gave them Cranial Plating. One little creature hit me for nine.'],
  },
  'Champions of Kamigawa': {
    for: ['Champions of Kamigawa has five great dragon spirits, and they’re no easier to bear dead. When my Kokusho dies, you lose five life and I gain five.', 'I love splice in Champions of Kamigawa. I add Glacial Ray to another Arcane spell, and the Ray stays in my hand for next time.'],
    against: ['Splice in Champions of Kamigawa only works with Arcane spells, and none of my old cards are Arcane. It’s a set that only talks to itself.', 'Beware of Sensei’s Divining Top from Champions of Kamigawa. They look at three cards, put them back and look again, and I’ve learned to knit.'],
  },
  'Betrayers of Kamigawa': {
    for: ['The ninjas in Betrayers of Kamigawa are a lovely trick. My little creature isn’t blocked, so I pick it up, and a ninja hits you instead.', 'I found an Umezawa’s Jitte in Betrayers of Kamigawa! It makes my creature bigger or yours smaller, or it gives me life, and I choose as I go.'],
    against: ['Umezawa’s Jitte from Betrayers of Kamigawa wins every fight it’s in. Whoever draws theirs first can stop shuffling.', 'I didn’t block an Ornithopter, and it turned into a Ninja of the Deep Hours. Since Betrayers of Kamigawa, I’m afraid of everything small.'],
  },
  'Saviors of Kamigawa': {
    for: ['Saviors of Kamigawa is for people who like to hold on to their cards. With seven in hand, a lot of my creatures get better.', 'Get a Pithing Needle from Saviors of Kamigawa. I name Umezawa’s Jitte, and there it lies, as much use as a spoon.'],
    against: ['Saviors of Kamigawa wants me to keep seven cards in my hand. I bought them to play them!', 'I cast Enduring Ideal from Saviors of Kamigawa, and then I read the rest of it. I can’t cast another spell for as long as the game lasts.'],
  },
  'Ravnica: City of Guilds': {
    for: ['In Ravnica, every guild is two colors that get along. Lightning Helix is red and white: it does three damage, and I gain three life.', 'I play Golgari from Ravnica. When I’d draw a card, I can put six into my graveyard instead, and my Golgari Grave-Troll comes back to my hand.'],
    against: ['They cast Glimpse the Unthinkable from Ravnica, and ten cards of my library went to the graveyard, for two mana. I was looking forward to those.', 'I wanted an Overgrown Tomb from Ravnica, and so did everybody else. It’s a Swamp and a Forest in one, and it costs more than my boots.'],
  },
  'Guildpact': {
    for: ['Ghost Council of Orzhova from Guildpact never stays to be destroyed. I pay one, I sacrifice a creature, and the whole council is gone until the turn ends.', 'I love bloodthirst in Guildpact. If I’ve hurt you this turn, my Scab-Clan Mauler comes down as a three-three with trample, for two mana.'],
    against: ['With replicate in Guildpact, they pay again and get the spell again. Somebody put all their mana into Gigadrowse, and everything I had was tapped.', 'Burning-Tree Shaman from Guildpact does one damage to me whenever I use an ability. I like my abilities; they’re why I bought the cards.'],
  },
  'Dissension': {
    for: ['I play Rakdos from Dissension. Once my hand is empty I’m hellbent, and then Infernal Tutor finds me any card I like.', 'The split cards in Dissension have a guild on each half. I’ve got Crime and Punishment, and I’m always being asked which one I’m holding.'],
    against: ['Spell Snare from Dissension costs one mana, and it counters any spell that costs two. All my best spells cost two.', 'Simic Sky Swallower from Dissension is a six-six that flies and tramples, and I can’t aim a spell at it. I blocked with a spider, out of pride.'],
  },
  'Coldsnap': {
    for: ['Snow is back in Coldsnap. Skred costs one mana, and it does a creature one damage for every snow permanent I have, and all my lands are snow.', 'Dark Depths from Coldsnap has ten ice counters on it. Melt them all, and out comes a twenty-twenty that flies; I’ve melted four.'],
    against: ['They had Counterbalance from Coldsnap, and a Sensei’s Divining Top to go with it. They kept turning up the right card, and I never got a spell through.', 'Surging Flame from Coldsnap has ripple, so one of them can turn up three more for free. I own one, which isn’t much of a ripple.'],
  },
  'Time Spiral': {
    for: ['Every pack of Time Spiral has a card from years ago in it. I opened a Psionic Blast, and I felt young again.', 'Suspend in Time Spiral is for patient people. I pay one mana for Ancestral Vision, wait four turns, and draw three cards.'],
    against: ['I suspended a Greater Gargadon from Time Spiral. It said I’d have it in ten turns. I was dead in six.', 'Time Spiral has flanking, shadow, storm, buyback and morph, all in one set. I have to ask my grandfather what my cards do.'],
  },
  'Planar Chaos': {
    for: ['Planar Chaos gives old cards to other colors. Damnation is Wrath of God, only it’s black, and I’ve waited years for it.', 'Harmonize from Planar Chaos draws three cards, and it’s green! The blue players are taking it badly.'],
    against: ['Somebody stopped my spell with one white mana. White! It was Mana Tithe from Planar Chaos, and I was one land short.', 'Pongify from Planar Chaos destroyed my dragon and gave me an ape. It’s a nice enough ape, but it isn’t a dragon.'],
  },
  'Future Sight': {
    for: ['Tarmogoyf from Future Sight costs two mana, and it grows with every type of card in the graveyards. Mine was a five-six before lunch.', 'Some cards in Future Sight have a strange new frame, as if they came from sets nobody has made yet. I love guessing which ones will come true.'],
    against: ['Steamflogger Boss from Future Sight helps me assemble Contraptions. I’ve asked in every shop, and nobody knows what a Contraption is.', 'Half the cards in Future Sight do something I’ve never seen on any other card. I spend the whole game reading, and then I lose.'],
  },
  'Lorwyn': {
    for: ['Lorwyn has planeswalkers, a new kind of card that fights beside you. My Garruk Wildspeaker makes a three-three Beast, and next turn he can make another.', 'In Lorwyn, I can evoke a Mulldrifter for three mana: it draws me two cards and goes away. Later in the game I pay five, and it stays and flies.'],
    against: ['Thoughtseize from Lorwyn takes the best card out of my hand for one black mana. It costs them two life, and it costs me the evening.', 'Cryptic Command from Lorwyn has four things on it, and they choose two. I’ve had all four happen to me by now, and I didn’t enjoy any.'],
  },
  'Morningtide': {
    for: ['I play faeries, and Morningtide gave them Bitterblossom. It costs me one life a turn, and every turn I get one more faerie that flies.', 'I like reinforce in Morningtide. My Hunting Triad makes three elves, or I discard it in the middle of a fight and put three counters on one creature.'],
    against: ['Every deck I meet has a Mutavault from Morningtide in it. It’s a land, so I can’t counter it, and then it gets up and hits me for two.', 'Somebody’s faeries hit me, and then they prowled out Notorious Throng from Morningtide: more faeries, and another turn. I went and made tea.'],
  },
  'Shadowmoor': {
    for: ['In Shadowmoor, a lot of cards can be paid for in either of two colors. I cast Boggart Ram-Gang with red, green or both, and it hits the same turn.', 'Kitchen Finks from Shadowmoor gives me two life, dies, comes back and gives me two more. I’ve never had such good houseguests.'],
    against: ['Shadowmoor has wither, so whatever fights my creature leaves it smaller for good. My dragon won, and now it’s a little dragon.', 'My opponent cast a Demigod of Revenge from Shadowmoor, and the two I’d killed came back with it. That’s fifteen damage, and all of it flies.'],
  },
  'Eventide': {
    for: ['Figure of Destiny from Eventide costs one mana, and it’s a one-one. I keep paying, and it ends up as an eight-eight that flies and strikes first.', 'With retrace in Eventide, I can discard a land and cast Raven’s Crime again from my graveyard. I’ve never been so glad to draw my ninth Swamp.'],
    against: ['Stigma Lasher from Eventide hit me once, and I couldn’t gain life for the rest of the game. My whole deck is about gaining life.', 'The hybrid cards in Eventide are all colors that don’t get along, like blue with red. My deck is green and white, so it got next to nothing.'],
  },
  'Shards of Alara': {
    for: ['Each shard in Shards of Alara has three colors. I play Naya, and my Woolly Thoctar is a five-four for three mana.', 'With exalted in Shards of Alara, I send one creature out alone, and everyone at home makes it bigger. My Akrasan Squire hit somebody for five.'],
    against: ['Cruel Ultimatum from Shards of Alara cost me a creature, three cards and five life. They got all of that for themselves, and they read it out slowly.', 'Blightning from Shards of Alara did three damage to me, and I had to discard two cards. I was only holding two.'],
  },
  'Conflux': {
    for: ['Path to Exile from Conflux gets rid of any creature I can target, for one white mana. They may fetch a land for it, and I think that’s only polite.', 'Conflux is for people who want all five colors. My Fusion Elemental takes one mana of each, and it’s an eight-eight for five.'],
    against: ['Progenitus from Conflux has protection from everything, and it hits for ten. I looked through my whole deck, and it’s all something.', 'Volcanic Fallout from Conflux can’t be countered, and it does two damage to every creature and both players. I play faeries, or I did.'],
  },
  'Alara Reborn': {
    for: ['With cascade in Alara Reborn, one spell brings another along for nothing. I cast Bloodbraid Elf, and a Lightning Bolt fell out of my deck after her.', 'Every card in Alara Reborn has more than one color, down to the last common. I laid mine out in a row, and it looked like market day.'],
    against: ['Maelstrom Pulse from Alara Reborn destroys a card, and every other card with its name. I had three Wild Nacatls on the table, and then I had a table.', 'I’ve only ever played green, and every card in Alara Reborn wants a second color. I opened five packs, and I can hardly cast a thing.'],
  },
  'Magic 2010': {
    for: ['Lightning Bolt is back in Magic 2010! It’s one red mana for three damage, and my grandfather and I finally play the same card.', 'Magic 2010 is the first core set in years with new cards in it. I opened a Serra Angel I’ve known all my life, and a Baneslayer Angel I’d never seen.'],
    against: ['They cast Sleep from Magic 2010, and all my creatures lay down until the turn after next. I was hit twice, and I was the only one awake for it.', 'After Magic 2010, there’s to be a new core set every year. I sold my cart for four Baneslayer Angels, and next summer they’ll want the horse.'],
  },
  'Zendikar': {
    for: ['With landfall in Zendikar, I’m glad of every land I draw. I play an Arid Mesa, I use it, and my little Steppe Lynx hits for four.', 'Bloodghast from Zendikar is never gone for long. I play a land, and it’s back from the graveyard, and I don’t pay any mana for it.'],
    against: ['Goblin Guide from Zendikar hits me for two on the very first turn. Now and then it finds me a land, which is kind of it, but I’m still losing.', 'They cast Spreading Seas from Zendikar on my only Mountain, and it’s an Island now. They even got to draw a card for it.'],
  },
  'Worldwake': {
    for: ['Celestial Colonnade from Worldwake is a land that turns into a four-four and flies. When I’ve nothing else to do with my mana, I hit people with a building.', 'I love multikicker in Worldwake. I keep on paying for Joraga Warcaller as I cast it, and with nine mana every other elf I have gets plus four.'],
    against: ['They had Jace, the Mind Sculptor from Worldwake, and he looked at my next card every turn. If it was any good, it went to the bottom.', 'Stoneforge Mystic from Worldwake finds their best Equipment, and then puts it down for two mana. It was an Umezawa’s Jitte, and I’d hoped I was done with those.'],
  },
  'Rise of the Eldrazi': {
    for: ['Student of Warfare from Rise of the Eldrazi costs one mana, and then I pay to level it up, turn by turn. At level seven it’s a four-four with double strike.', 'Rise of the Eldrazi has huge creatures, and I get to live to cast them. I sat behind my Overgrown Battlement, and then out came Ulamog’s Crusher.'],
    against: ['Emrakul, the Aeons Torn from Rise of the Eldrazi costs fifteen mana, so I didn’t worry. They’d found a way not to pay, and one attack cost me six permanents.', 'I put twelve levels on my Transcendent Master from Rise of the Eldrazi, one at a time. Somebody paid one blue mana, and it was back in my hand without any.'],
  },
  'Magic 2011': {
    for: ['Scry is back in Magic 2011. For one blue mana, Preordain lets me put the top two cards on the bottom if I don’t like them, and then I draw.', 'There’s a Titan for every color in Magic 2011, and each does something when it comes in and again when it attacks. My Sun Titan got me back two White Knights.'],
    against: ['They cast Primeval Titan from Magic 2011 and fetched two lands. It attacked, they fetched two more, and I was still looking for my fourth.', 'Leyline of Sanctity from Magic 2011 can start the game on the table if it’s in their first hand. I play burn, and I couldn’t aim any of it at them.'],
  },
  'Scars of Mirrodin': {
    for: ['I love metalcraft in Scars of Mirrodin. Once I have three artifacts, my Galvanic Blast does four damage instead of two, and it still costs one mana.', 'Wurmcoil Engine from Scars of Mirrodin is a six-six, and I gain life whenever it hits. They finally destroyed mine, and then I had two smaller ones.'],
    against: ['With infect in Scars of Mirrodin, ten poison counters and I’m out. I still had all twenty of my life, and it was no use to me.', 'Skinrender from Scars of Mirrodin is a three-three, and it shrinks a creature of mine by three as it comes in. I’ve stopped getting attached to them.'],
  },
  'Mirrodin Besieged': {
    for: ['Green Sun’s Zenith from Mirrodin Besieged puts a green creature from my deck right onto the table. Then it shuffles itself back in, so I may draw it again.', 'I love battle cry in Mirrodin Besieged. My Signal Pest has no power at all, but when it attacks, everybody who came along hits for one more.'],
    against: ['I was hit with a Sword of Feast and Famine from Mirrodin Besieged. I had to discard a card, and all their lands untapped, so the famine was mine.', 'Inkmoth Nexus from Mirrodin Besieged is a land, until it gets up, flies over and poisons me. I can’t even trust the scenery.'],
  },
  'New Phyrexia': {
    for: ['In New Phyrexia, a lot of cards let me pay two life in place of a colored mana. I play green, and I still get to cast Dismember.', 'Batterskull from New Phyrexia brings along its own germ to carry it, and that makes a four-four with lifelink. If they kill the germ, I hand it to somebody else.'],
    against: ['Mental Misstep from New Phyrexia counters any spell that costs one, and two life will pay for it. They stopped my first turn before they’d played a land.', 'Karn Liberated from New Phyrexia can start the whole game over. I was losing the first one, so I didn’t mind, and then I lost the second.'],
  },
  'Magic 2012': {
    for: ['Bloodthirst is back in Magic 2012. My Goblin Fireslinger does one damage to you, and then my Stormblood Berserker comes in as a three-three for two mana.', 'Phantasmal Bear from Magic 2012 is a two-two for one blue mana, but it’s gone if anybody targets it. With Lord of the Unreal out, you can’t.'],
    against: ['I let their Primordial Hydra from Magic 2012 live, because it was only a two-two. Three turns later it was a sixteen-sixteen with trample.', 'All five Titans are in Magic 2012 again, so that’s another year of Frost Titan. My best creature hasn’t untapped since last summer.'],
  },
  'Innistrad': {
    for: ['Snapcaster Mage from Innistrad lets me cast a spell again from my graveyard. I’ve stopped two dragons with the same Mana Leak.', 'The werewolves in Innistrad are printed on both sides. If nobody casts a spell for a whole turn, night falls, and I turn them over.'],
    against: ['They put a Butcher’s Cleaver on an Invisible Stalker from Innistrad. I couldn’t block it or aim at it, and they gained life every time it hit me.', 'Liliana of the Veil from Innistrad makes us both discard a card, turn after turn. They’d planned for that, and I’d grown fond of my hand.'],
  },
  'Dark Ascension': {
    for: ['Lingering Souls from Dark Ascension makes two Spirits that fly, and with flashback it makes two more. That’s four creatures on one card!', 'I love undying in Dark Ascension. My Strangleroot Geist dies, and it’s back at once with a counter on it, as a three-two.'],
    against: ['I play spells, not creatures, and Thalia from Dark Ascension makes each of them cost one more. I was a land short until it was over.', 'I killed the same Gravecrawler from Dark Ascension four times in one game. As long as they have another Zombie, they pay one black mana and it’s back.'],
  },
  'Avacyn Restored': {
    for: ['A miracle in Avacyn Restored is cheap if it’s the first card I draw in a turn. I turned up Entreat the Angels when I needed it, and I got three angels!', 'With soulbond in Avacyn Restored, two creatures pair up, and both get better. I paired Wolfir Silverheart with a little elf, and the elf hit for five.'],
    against: ['They drew Bonfire of the Damned from Avacyn Restored, and it cost them next to nothing. It burned me and every creature I had, and none of theirs.', 'I play blue, and Cavern of Souls from Avacyn Restored is a land that stops me from countering their creatures. My Mana Leaks may as well stay at home.'],
  },
  'Magic 2013': {
    for: ['Thragtusk from Magic 2013 gives me five life when it comes, and a three-three when it goes. They’ve stopped killing it, out of spite.', 'Rancor is back in Magic 2013. For one green mana my creature hits for two more and tramples, and when it dies, the Rancor comes back to my hand.'],
    against: ['They cast Nicol Bolas, Planeswalker from Magic 2013. He destroyed my Oblivion Ring, and then he took my Serra Angel, and she’s been hitting me ever since.', 'My four Spirits fly, so I felt safe. Then Thundermaw Hellkite from Magic 2013 came in, killed all four, and hit me for five on the same turn.'],
  },
  'Return to Ravnica': {
    for: ['With overload in Return to Ravnica, I pay more, and one small spell hits everything. My Cyclonic Rift sent back all they had but their lands.', 'I play Selesnya from Return to Ravnica. Whenever I populate, I get a copy of a token I have, so one good Centaur turns into a whole street of them.'],
    against: ['They cast Sphinx’s Revelation from Return to Ravnica at the end of my turn, for eight life and eight cards. I’d nearly had them.', 'Supreme Verdict from Return to Ravnica destroys every creature, and it can’t be countered. I play blue, and I’d been saving a counterspell all day.'],
  },
  'Gatecrash': {
    for: ['I love evolve in Gatecrash. My Cloudfin Raptor starts out as a zero-one that flies, and it grows whenever something bigger moves in beside it.', 'Battalion in Gatecrash is for people who attack with three or more. My Boros Elite costs one mana, and with two friends along he’s a three-three.'],
    against: ['With extort in Gatecrash, they pay one more mana with every spell and take one life off me. I lost nine like that, and I never saw anything to block.', 'My Thragtusk was about to give me five life, and they cast Skullcrack from Gatecrash. Nobody could gain any that turn, and I lost three.'],
  },
  "Dragon's Maze": {
    for: ['With fuse in Dragon’s Maze, I can cast both halves of a split card at once. Far sends one creature home, and Away makes you sacrifice another.', 'With Maze’s End from Dragon’s Maze and ten different Gates, I win the game on the spot. I got to nine once, and I had to hold on to the table.'],
    against: ['I cast one spell on their turn, and Voice of Resurgence from Dragon’s Maze gave them an Elemental for it. So I killed the Voice, and they got another.', 'Every pack of Dragon’s Maze has a land in it, and mine is always a Guildgate. My neighbor opened a Breeding Pool, and he only plays red.'],
  },
  'Magic 2014': {
    for: ['The slivers are back in Magic 2014, and they share whatever they’ve got. My little Galerider Sliver flies, so my great big Megantic Sliver flies too.', 'With Young Pyromancer from Magic 2014, I get an Elemental for every instant or sorcery I cast. I only meant to Shock somebody, and I made a friend.'],
    against: ['My grandfather’s slivers helped every sliver on the table, even mine. The ones in Magic 2014 only help their own side, and they’ve grown legs to do it with.', 'I saved up for two years to buy a Mutavault, and then they put it in Magic 2014. The boy next door opened one, and he asked me if it was any good.'],
  },
  'Theros': {
    for: ['I love heroic in Theros. I cast Gods Willing on my Favored Hoplite, and he gets a counter, and nothing can hurt him for the rest of the turn.', 'With bestow in Theros, I can cast a creature as an Aura. They killed the one that was wearing my Boon Satyr, and the Satyr stayed and fought on.'],
    against: ['On the very first turn they cast Thoughtseize from Theros, looked at my whole hand and took the best card. It cost them two life, and it cost me the game.', 'Elspeth, Sun’s Champion from Theros makes three Soldiers a turn, or she destroys every creature with power four or more. My giants have all started to slouch.'],
  },
  'Born of the Gods': {
    for: ['Courser of Kruphix from Born of the Gods lets me play lands right off the top of my deck, and I gain a life for each. I’m never short of a field.', 'I tap my Pain Seer from Born of the Gods to play a Springleaf Drum, so he needn’t go near a fight. When he untaps, I pay some life and get a card.'],
    against: ['With tribute in Born of the Gods, I get to choose, and I’m wrong both ways. Their Fanatic of Xenagos is a four-four for good, or it’s a four-four and hits me at once.', 'Spirit of the Labyrinth from Born of the Gods won’t let anyone draw more than one card a turn. I play blue, and that was the whole of my plan.'],
  },
  'Journey into Nyx': {
    for: ['I love constellation in Journey into Nyx. With Eidolon of Blossoms out, I draw a card for every enchantment I play, and she counts herself as the first.', 'With strive in Journey into Nyx, I pay a bit more and aim at one more creature. I cast Launch the Fleet on four of mine, and eight of them came at you.'],
    against: ['Eidolon of the Great Revel from Journey into Nyx does two damage to me for each cheap spell I cast. I’m a thrifty person, and it nearly killed me.', 'They had Athreos, God of Passage from Journey into Nyx. Each time I killed something, I could pay three life or watch it go back to their hand.'],
  },
  'Magic 2015': {
    for: ['Convoke is back in Magic 2015, so my creatures can help pay for my spells. I tapped four goblins, and Stoke the Flames did four damage for no mana at all.', 'Each Soul in Magic 2015 is a six-six, and it has one more favor to do once it’s dead. My Soul of Innistrad got me back three creatures from the graveyard.'],
    against: ['Goblin Rabblemaster from Magic 2015 costs three mana, and he brought them a new goblin every turn. I was still tidying up the small ones when he hit me himself.', 'Hornet Queen from Magic 2015 is five creatures on one card, and they all fly and have deathtouch. My dragon won’t leave the house.'],
  },
  'Khans of Tarkir': {
    for: ['With delve in Khans of Tarkir, my graveyard helps to pay. I cast Treasure Cruise for one blue mana, and I drew three cards.', 'Morph is back in Khans of Tarkir. You thought that my face-down card was a two-two, and then I turned it over, and it was a Woolly Loxodon.'],
    against: ['Siege Rhino from Khans of Tarkir takes three life from me and gives it to them, and then it’s a four-five with trample. They had one three turns in a row.', 'My clan in Khans of Tarkir has three colors, and I had lands for two of them. All my best cards stayed in my hand and watched.'],
  },
  'Fate Reforged': {
    for: ['With manifest in Fate Reforged, the top card of my deck comes down as a two-two, face down. If it’s a creature, I can pay for it and turn it over.', 'My Humble Defector from Fate Reforged draws me two cards, and then he’s yours. You draw two, and he’s mine again, so we both like him.'],
    against: ['Crux of Fate from Fate Reforged destroys all the Dragons, or else everything that isn’t one. They play Dragons, and I play rabbits.', 'Gurmag Angler from Fate Reforged costs seven mana, but their graveyard paid for six of it. I met a five-five on the third turn.'],
  },
  'Dragons of Tarkir': {
    for: ['Collected Company from Dragons of Tarkir looks at my top six cards and puts two small creatures on the table. I do it at the end of your turn, to be polite.', 'It pays to hold a Dragon in Dragons of Tarkir. If I show you one, my Draconic Roar does three damage to your creature, and three to you as well.'],
    against: ['Roast from Dragons of Tarkir does five damage to a creature, as long as it can’t fly. I bought four of them, for a set that’s full of Dragons.', 'Dragonlord Silumgar from Dragons of Tarkir took my best creature, and they keep it for as long as they keep him. I was beaten by my own angel.'],
  },
  'Magic Origins': {
    for: ['Jace, Vryn’s Prodigy from Magic Origins is a boy who costs two mana. He fills my graveyard, and once it has five cards in it, I turn him over, and he’s a planeswalker.', 'I feed Hangarback Walker from Magic Origins a mana whenever I have one to spare. They finally killed it, and then I had four Thopters that fly.'],
    against: ['Demonic Pact from Magic Origins did me three good turns. On the fourth it had one thing left to do, and that was to lose me the game.', 'They say that Magic Origins is the last summer core set for a while. It didn’t go quietly: Languish gave every creature minus four, and I’d only just put out my elves.'],
  },
  'Battle for Zendikar': {
    for: ['Gideon, Ally of Zendikar makes me a Knight every turn, and he’s from Battle for Zendikar. Once I have enough Knights, he gets up and fights as a five-five.', 'I love the Allies in Battle for Zendikar. With rally, each new one helps them all: my Lantern Scout came in, and everybody who hit you gained me life.'],
    against: ['Void Winnower from Battle for Zendikar won’t let me cast a spell if its cost is even. Zero is even, too, and the card says so, as if I’d been going to argue.', 'With ingest in Battle for Zendikar, Mist Intruder exiles the top card of my deck when it hits me. Then a Processor puts it in my graveyard, and gets paid for it.'],
  },
  'Oath of the Gatewatch': {
    for: ['Some cards in Oath of the Gatewatch want colorless mana, and that’s what Wastes are for. It’s a basic land with nothing on it at all, and I’ve never felt so at home.', 'Surge in Oath of the Gatewatch makes my second spell of a turn cheaper. I cast something small, then Crush of Tentacles, and the only creature left was my new octopus.'],
    against: ['They had two Eldrazi Temples, and Reality Smasher from Oath of the Gatewatch hit me on turn three. I may aim a spell at it, if I throw away a card as well.', 'While Kalitas from Oath of the Gatewatch is out, my creatures don’t die. They’re exiled, and each one leaves a Zombie behind, and the Zombie isn’t mine.'],
  },
  'Shadows over Innistrad': {
    for: ['I love the Clues in Shadows over Innistrad. My Thraben Inspector costs one mana and finds one on the way in, and for two more I get to draw a card.', 'They made me discard Fiery Temper from Shadows over Innistrad. It has madness, so I thanked them, paid one red mana and hit them for three.'],
    against: ['Triskaidekaphobia from Shadows over Innistrad kills anybody who has exactly thirteen life. I was at fourteen, and all they did was take one.', 'I had a good block for everything. Then Archangel Avacyn from Shadows over Innistrad flew in, in the middle of it, and nothing of theirs could be destroyed.'],
  },
  'Eldritch Moon': {
    for: ['Emrakul, the Promised End from Eldritch Moon costs less for every type of card in my graveyard. I cast it for seven, and then I got to play your whole next turn for you.', 'I love emerge in Eldritch Moon. I give up a creature that was done for anyway, and an Elder Deep-Fiend climbs out of it and taps four of your things.'],
    against: ['Collective Brutality from Eldritch Moon took my best spell, killed my elf and drained me for two, all for two mana. They had to discard two cards for that, and they wanted to.', 'I cast my best spell, and a Spell Queller from Eldritch Moon flew down and took it away. I get it back if the Queller leaves, but that spell was how I make things leave.'],
  },
  'Kaladesh': {
    for: ['Kaladesh has vehicles. One small creature climbs aboard my Smuggler’s Copter, and it’s a three-three that flies and lets me trade a bad card for a new one.', 'I like energy in Kaladesh, because I can save it up and spend it when I please. My Longtusk Cub began as a two-two, and it’s a seven-seven by now.'],
    against: ['They had an Aetherworks Marvel from Kaladesh, and out came a thirteen-thirteen on turn four. I had three lands and a bird.', 'I attacked into an empty table, and a Torrential Gearhulk from Kaladesh stood up on it. It’s a five-six, and it cast their best instant again for nothing.'],
  },
  'Aether Revolt': {
    for: ['Fatal Push from Aether Revolt gets rid of a small creature for one black mana. With revolt, if something of mine has left the table that turn, it can be a bigger one.', 'I like improvise in Aether Revolt, where my artifacts help to pay. I tapped three trinkets, and Herald of Anguish cost me four mana instead of seven.'],
    against: ['They had Saheeli Rai copy a Felidar Guardian from Aether Revolt, and the copy reset Saheeli, and she did it again. I’m told it never stops, and I didn’t stay to check.', 'I tried to kill a Walking Ballista from Aether Revolt. It took off all its counters first, and shot one of my elves with each.'],
  },
  'Amonkhet': {
    for: ['I love embalm in Amonkhet. My Angel of Sanctions died, so I wrapped her up and brought her back, and she took a second thing away from you.', 'Glorybringer from Amonkhet attacks the turn it lands, and if I exert it, it burns one of your creatures for four. It’s tired next turn, but so are you.'],
    against: ['Half the creatures in Amonkhet hurt their own side. Channeler Initiate looks huge for two mana, until you see the three -1/-1 counters that come with it.', 'I lost to Approach of the Second Sun from Amonkhet. They cast it, gained seven life and cast it again, and nobody had attacked me all day.'],
  },
  'Hour of Devastation': {
    for: ['Hour of Devastation has The Scarab God. It raises creatures from my graveyard and yours, and if you kill it, it only goes back to my hand.', 'I love eternalize in Hour of Devastation. Champion of Wits draws me two cards early on, and late in the game it’s back as a 4/4 and draws me four.'],
    against: ['The card Hour of Devastation does five damage to every creature, and even gods aren’t indestructible that turn. I’d just put down my second god.', 'In Hour of Devastation even the lands burn you. I thought I was safe at two life, and then they sacrificed a Desert to Ramunap Ruins.'],
  },
  'Ixalan': {
    for: ['When a creature explores in Ixalan, I get a land, or else the creature gets bigger. I play Merfolk Branchwalker for two mana, and I’m happy either way.', 'I love the Dinosaurs in Ixalan, and enrage most of all. They hit my Ripjaw Raptor with a Lightning Strike, and it lived, and I drew a card.'],
    against: ['Hostage Taker from Ixalan took my best creature, and then they paid for it and played it themselves. Nobody even sent me a ransom note.', 'I attacked with five creatures, and they cast Settle the Wreckage from Ixalan. I got five basic lands for them, and I had nothing left to cast.'],
  },
  'Rivals of Ixalan': {
    for: ['Ghalta, Primal Hunger from Rivals of Ixalan costs twelve mana, less all the power I have out. I had ten, so I got a twelve-twelve with trample for two.', 'With ascend in Rivals of Ixalan, I need ten permanents once, and the city’s blessing is mine for good. Then my Wayward Swordtooth finally gets out of bed.'],
    against: ['Polyraptor from Rivals of Ixalan makes a copy of itself whenever it’s hurt. I’ve hurt it three times now, and there are four of it.', 'Ravenous Chupacabra from Rivals of Ixalan destroys a creature of mine just by turning up. Then it stays, and I still have to deal with the Chupacabra.'],
  },
  'Dominaria': {
    for: ['I love the Sagas in Dominaria. History of Benalia gives me a Knight, then another one, and in the third chapter they all hit harder.', 'Serra Angel and Llanowar Elves are both in Dominaria. My grandmother hasn’t opened a pack for years, and she didn’t have to read either of them.'],
    against: ['Teferi, Hero of Dominaria draws them a card every turn, and untaps two of their lands. They had no creatures at all, and it took them an hour to beat me.', 'I play little elves, and they cast Goblin Chainwhirler from Dominaria. It did one damage to every creature I had, and one was all it took.'],
  },
  'Core Set 2019': {
    for: ['The five Elder Dragons are back in Core Set 2019, and you needn’t pay for them every turn any more. My grandfather says that they’ve been spoiled.', 'With Arcades, the Strategist from Core Set 2019, my walls can attack, and they hit as hard as they are tough. My Wall of Mist won me a game on its own.'],
    against: ['Nicol Bolas, the Ravager from Core Set 2019 makes me discard a card just for turning up. Then they pay seven more, and he turns over and gets worse.', 'With Omniscience from Core Set 2019, everything in their hand was free. It costs ten mana, and I’d let them get to ten because I was curious.'],
  },
  'Guilds of Ravnica': {
    for: ['When I surveil in Guilds of Ravnica, I can put my top card in the graveyard. I did it with a Creeping Chill, and that did three damage to you from there.', 'I love jump-start in Guilds of Ravnica. I cast Chemister’s Insight, and then I throw away a land I don’t need and cast it again out of the graveyard.'],
    against: ['Niv-Mizzet, Parun from Guilds of Ravnica does one damage for every card they draw. They also draw one for every instant I cast, so I’m helping.', 'With Experimental Frenzy from Guilds of Ravnica, they can’t play the cards in their hand, only the top of their deck. I felt sorry for them, for about six spells.'],
  },
  'Ravnica Allegiance': {
    for: ['With afterlife in Ravnica Allegiance, my creatures leave Spirits behind when they die. Kill my Ministrant of Obligation, and I get two, and they fly.', 'I play Rakdos from Ravnica Allegiance. If you’ve lost life this turn, Light Up the Stage costs me one mana, and I get two more cards to play.'],
    against: ['They had Wilderness Reclamation from Ravnica Allegiance. They used all their lands on their own turn, untapped them at the end, and used them again on mine.', 'Smothering Tithe from Ravnica Allegiance wants two mana whenever I draw a card, or they get a Treasure. I never have the two, and now they’re rich.'],
  },
  'War of the Spark': {
    for: ['I have Feather, the Redeemed from War of the Spark, so my Defiant Strike comes back to my hand every turn. I’ve drawn nine cards today with one piece of cardboard.', 'With amass in War of the Spark, I don’t get a crowd of Zombies, I get one that keeps growing. My Dreadhorde Invasion feeds it every turn, and it’s a seven-seven now.'],
    against: ['I play blue, and with Teferi, Time Raveler from War of the Spark out, I can’t cast a thing on their turn. I’ve been holding the same counterspell since lunch.', 'Karn, the Great Creator from War of the Spark fetched them a Mycosynth Lattice, and then my lands wouldn’t give me any mana. I had nine of them, all very pretty.'],
  },
  'Modern Horizons': {
    for: ['I cast Ephemerate from Modern Horizons on my Wall of Blossoms, and it left and came back and drew me a card. Next turn the spell rebounds, and I do it all again.', 'With The First Sliver from Modern Horizons, every sliver I cast brings another spell along, and that’s mostly slivers too. I cast one, and I had to borrow a chair.'],
    against: ['Hogaak, Arisen Necropolis from Modern Horizons costs seven, and they aren’t allowed to spend mana on it. I took it for a misprint until turn two, when it hit me for eight.', 'I waited until all their lands were tapped. Then they gave up one blue card from their hand, and Force of Negation from Modern Horizons stopped my best spell.'],
  },
  'Core Set 2020': {
    for: ['Once I have seven lands with different names, Field of the Dead from Core Set 2020 makes me a Zombie for every land I play. I’ve stopped packing creatures.', 'Risen Reef from Core Set 2020 finds me a land or a card for every Elemental I play. I sat down with seven cards, and now I need a second table.'],
    against: ['Golos, Tireless Pilgrim from Core Set 2020 fetches them any land they like, and it’s always Field of the Dead. I’ve met the same pilgrim five times today.', 'I got rid of Chandra, Awakened Inferno from Core Set 2020, but she’d left me two emblems, and they burn me every turn. I lost to somebody who wasn’t there.'],
  },
  'Throne of Eldraine': {
    for: ['I love adventures in Throne of Eldraine. My Bonecrusher Giant goes off to Stomp on something for two damage, and then I can cast him as well.', 'Once Upon a Time from Throne of Eldraine is free if it’s my first spell of the game. It finds me a creature or a land, and we all live happily until turn four.'],
    against: ['Oko, Thief of Crowns from Throne of Eldraine turned my dragon into an Elk, with nothing written on it at all. Then he made another Elk, out of their lunch.', 'Cauldron Familiar from Throne of Eldraine takes a life from me whenever it comes in. They bake the cat in a Witch’s Oven and get a Food, and for a Food they get the cat.'],
  },
  'Theros Beyond Death': {
    for: ['I love escape in Theros Beyond Death. My Woe Strider died, so I exiled four other cards from my graveyard and cast it again, and it came back bigger.', 'Kiora Bests the Sea God from Theros Beyond Death gives me an eight-eight Kraken. Then it taps all your creatures, and then it takes the best one.'],
    against: ['They’d drawn their whole library, and I thought I’d won. Then they cast Thassa’s Oracle from Theros Beyond Death, and it turns out that’s how you win.', 'I’ve killed Uro, Titan of Nature’s Wrath from Theros Beyond Death three times today. They gain three life and draw a card whenever he’s back, and I only get older.'],
  },
  'Ikoria: Lair of Behemoths': {
    for: ['I love mutate in Ikoria. I put Gemrazer on top of my little Essence Symbiote, and I had one big creature, two more life, and your artifact in pieces.', 'I spend the whole game cycling cards from Ikoria, and nobody minds. Then Zenith Flare counts them all in my graveyard, and does that much damage to you.'],
    against: ['Lurrus of the Dream-Den from Ikoria can wait outside the game as a companion, so they always have it. I lost to a card that wasn’t even in their deck.', 'They attacked with three little goblins, and Winota, Joiner of Forces from Ikoria found a Human to go with each of them. I’d only got ready for three.'],
  },
  'Core Set 2021': {
    for: ['There’s a Shrine for every color in Core Set 2021, and the more I have, the more each one does. With four out, Sanctum of Stone Fangs drains them for four a turn.', 'With Pack Leader from Core Set 2021, my other Dogs are bigger, and they take no combat damage when it attacks. Who’s a good deck? My deck is!'],
    against: ['They can use Teferi, Master of Time from Core Set 2021 on anybody’s turn. He gets them a new card on theirs and another on mine, and I only get the one.', 'Ugin, the Spirit Dragon is back in Core Set 2021, and he exiled everything I had with a color. That left my Solemn Simulacrum, who looked the way I felt.'],
  },
  'Zendikar Rising': {
    for: ['Shatterskull Smashing from Zendikar Rising is a spell with a land on the back. I play the land if I’m short of one, and burn two of your creatures if I’m not.', 'I had a full party in Zendikar Rising: Cleric, Rogue, Warrior and Wizard. Spoils of Adventure cost me two mana instead of six, and I drew three cards.'],
    against: ['Omnath, Locus of Creation from Zendikar Rising gives them four life for one land, four mana for the next and four damage to me for the third. They had all three in one turn.', 'Ruin Crab from Zendikar Rising puts three of my cards in the graveyard for every land they play. I hadn’t lost a single life when I ran out of cards.'],
  },
  'Kaldheim': {
    for: ['With foretell in Kaldheim, I can pay for a card in two parts. I hid Doomskar on my second turn, and on my third it destroyed every creature there was.', 'Esika’s Chariot from Kaldheim brings two Cats, and they can drive it between them. Each time it attacks, I get one more Cat, and I’ve run out of saucers.'],
    against: ['Alrund’s Epiphany from Kaldheim gives them two Birds and another turn. They cast three in a row, and I went and had my dinner.', 'I killed an Old-Growth Troll from Kaldheim, and it turned into part of a forest. Then they paid one mana, and that part of the forest turned into a Troll.'],
  },
  'Strixhaven: School of Mages': {
    for: ['I love learn in Strixhaven. My little Eyetwitch died, and I got to fetch Mascot Exhibition from outside the game, and that’s three creatures on one card.', 'With magecraft in Strixhaven, every instant or sorcery does a bit extra. My Clever Lumimancer costs one mana, and after three cheap spells it hit you for six.'],
    against: ['Expressive Iteration from Strixhaven costs them two mana, and they get to use two of their top three cards. They never run out, and I ran out an hour ago.', 'Elite Spellbinder from Strixhaven looked at my hand, and now my best card costs two more. I’d still cast it, if I weren’t being hit for three in the air.'],
  },
  'Modern Horizons 2': {
    for: ['Ragavan from Modern Horizons 2 costs me one mana. If he gets through, I have a Treasure, and I may cast the top card of your deck while you watch.', 'Urza’s Saga from Modern Horizons 2 is a land that makes me two Constructs, and then it finds me a cheap artifact. It does more in three turns than I do.'],
    against: ['They had no mana left, so I attacked. Solitude from Modern Horizons 2 only wants a white card out of their hand, and there went my best creature.', 'With Chatterfang from Modern Horizons 2, every token they make brings a Squirrel along. They play one card, and I need a longer table.'],
  },
  'Adventures in the Forgotten Realms': {
    for: ['I love the dungeons in Adventures in the Forgotten Realms. Each time my Nadaar attacks, we go one room further in, and there’s something in every room.', 'Portable Hole from Adventures in the Forgotten Realms costs one mana. Anything small of theirs goes in, and it stays in for as long as I have the Hole.'],
    against: ['I had a Treasure Chest from Adventures in the Forgotten Realms, and I rolled a one. It was trapped, and I lost three life to my own furniture.', 'Power Word Kill from Adventures in the Forgotten Realms kills anything but an Angel, a Demon, a Devil or a Dragon. I play bears.'],
  },
  'Innistrad: Midnight Hunt': {
    for: ['Faithful Mending from Innistrad: Midnight Hunt gains me two life, and I draw two cards and discard two. Later I cast it again, from the graveyard.', 'For coven in Innistrad: Midnight Hunt, I need three creatures with different powers. I’ve a one, a two and a three, and my Candlegrove Witch is off the ground.'],
    against: ['If I don’t cast a spell on my turn in Innistrad: Midnight Hunt, it’s night, and all their Werewolves turn over. I was short of lands as it was.', 'The Meathook Massacre from Innistrad: Midnight Hunt swept my whole side away. They stayed at the table with it, and every creature I lost after that gave them a life.'],
  },
  'Innistrad: Crimson Vow': {
    for: ['A Blood token from Innistrad: Crimson Vow turns a card I don’t want into a new one, for one mana. I threw away my ninth land, and drew a Dreadfeast Demon.', 'I like training in Innistrad: Crimson Vow. My Apprentice Sharpshooter attacks beside somebody stronger, and it gets a counter every time.'],
    against: ['With Toxrill from Innistrad: Crimson Vow out, my creatures shrink at the end of every turn, theirs and mine. When one dies of it, they get a Slug.', 'I play blue, and I can’t counter Hullbreaker Horror from Innistrad: Crimson Vow. After that, each spell they cast puts something of mine back in my hand.'],
  },
  'Kamigawa: Neon Dynasty': {
    for: ['Rabbit Battery from Kamigawa: Neon Dynasty is a rabbit, and it’s also a battery. I strap it to my samurai for one red mana, and off they both go with haste.', 'I love channel in Kamigawa: Neon Dynasty. Boseiju, Who Endures is a land when I’m short of one, and when I’m not, I throw it at your best artifact.'],
    against: ['I attacked with my dragon, and they cast The Wandering Emperor from Kamigawa: Neon Dynasty in the middle of it. The dragon’s in exile, and they gained two life.', 'Invoke Despair from Kamigawa: Neon Dynasty took my only creature. I had no enchantment and no planeswalker, so I lost four life, and they drew two cards.'],
  },
  'Streets of New Capenna': {
    for: ['I love alliance in Streets of New Capenna. My Devilish Valet has one power, and it doubles for each creature I bring in, so after four of them he hit you for sixteen.', 'Jetmir’s Garden from Streets of New Capenna is a land for three of my colors. If I have lands enough, I pay three mana, throw it away and draw a card.'],
    against: ['If anyone casts two spells in a turn, their Ledger Shredder from Streets of New Capenna connives. It was my second spell, and their bird got bigger.', 'Unlicensed Hearse from Streets of New Capenna took my graveyard away, two cards at a time. It was an 8/8 when it was done, and then it ran me over.'],
  },
  'Dominaria United': {
    for: ['There’s a legend in every pack of Dominaria United. I’ve opened three, and I got a king, a queen and Squee.', 'I love domain in Dominaria United. With all five kinds of basic land out, my Leyline Binding costs one mana, and it takes away any one thing of yours that isn’t a land.'],
    against: ['Sheoldred, the Apocalypse from Dominaria United takes two life from me for every card I draw. I have to draw one every turn, and it used to be my favorite part.', 'I had six little creatures, and Temporary Lockdown from Dominaria United took away everything that costs two or less. It’s been temporary since Tuesday.'],
  },
  "The Brothers' War": {
    for: ['I like prototype in The Brothers’ War. My Steel Seraph can be a three-three that flies for three mana, or I can wait until I have six and get a five-four.', 'Every pack of The Brothers’ War has an old artifact in it, in the old frame. I opened a Wurmcoil Engine, and I’ve been carrying it around to show people.'],
    against: ['I had four little machines out, and they cast Brotherhood’s End from The Brothers’ War. It can break every artifact that costs three or less, and I can’t afford the others.', 'Portal to Phyrexia from The Brothers’ War made me sacrifice three creatures. Now it brings a dead one back every turn, and never to my side.'],
  },
  'Phyrexia: All Will Be One': {
    for: ['I like toxic in Phyrexia: All Will Be One. My Crawling Chorus costs one mana and poisons you when it hits, and if it dies, it leaves a toxic Mite to carry on.', 'With Elesh Norn from Phyrexia: All Will Be One, whatever my creatures do on the way in, they do twice. My Annex Sentry came in and took two of your things.'],
    against: ['All my creatures are green. For two life, Skrelv from Phyrexia: All Will Be One lets their best attacker walk past every one of them.', 'I had nine poison counters, and nothing of theirs could get through. Then they cast Experimental Augury from Phyrexia: All Will Be One, and it proliferates.'],
  },
  'March of the Machine': {
    for: ['March of the Machine puts old friends together on one card. My Yargle and Multani has 18 power, and not one word of rules to remember.', 'I love the battles in March of the Machine. Invasion of Zendikar found me two lands, and once I’d beaten it, it turned over and was a 4/4.'],
    against: ['Sunfall from March of the Machine exiled all nine creatures on the table, mine and theirs. For two more mana, theirs came back as one 9/9.', 'Do I attack my own Invasion of Tarkir, or my opponent? With the battles in March of the Machine, I always find out afterwards that it was the other one.'],
  },
  'The Lord of the Rings: Tales of Middle-earth': {
    for: ['I love it when the Ring tempts me in Tales of Middle-earth. I give it to my smallest creature, and nothing with greater power can block him.', 'Lórien Revealed from Tales of Middle-earth is never a bad draw. Early on, I pay one mana and swap it for an Island, and later it draws me three cards.'],
    against: ['I drew three extra cards, and their Orcish Bowmasters from Tales of Middle-earth shot me for each one. Their Army grew every time, too.', 'The One Ring from Tales of Middle-earth keeps them safe from everything for a turn. Then it draws them one card, then two, then three, and I’m still on my one.'],
  },
  'Wilds of Eldraine': {
    for: ['I love Up the Beanstalk from Wilds of Eldraine. It draws me a card on the way in, and then one more for every spell I cast that costs five or more.', 'With bargain in Wilds of Eldraine, I give something up and my spell gets better. I fed Beseech the Mirror a Food, and it found my best four-drop and cast it for nothing.'],
    against: ['I killed their best creature, and it was Not Dead After All, from Wilds of Eldraine. It got back up with a Wicked Role on, and when I killed it again, I lost a life.', 'Asinine Antics from Wilds of Eldraine put a Cursed Role on everything I had. My dragon, my angel and my giant were all 1/1s, and they lost to some mice.'],
  },
  'The Lost Caverns of Ixalan': {
    for: ['I love discover in The Lost Caverns of Ixalan. My Trumpeting Carnosaur is a seven-six with trample, and it brings a free spell along with it.', 'I like craft in The Lost Caverns of Ixalan. Tithing Blade costs them a creature for two mana, and later on I turn it into a tomb that drains them every turn.'],
    against: ['Get Lost from The Lost Caverns of Ixalan destroys my best creature for two mana, and leaves me two maps. I’ve got nobody left to send.', 'With Bonehoard Dracosaur from The Lost Caverns of Ixalan, they get two more cards every turn, and a present with them. I get one card, and it’s a Swamp.'],
  },
  'Murders at Karlov Manor': {
    for: ['I love the Cases in Murders at Karlov Manor. I solve my Case of the Stashed Skeleton by losing the Skeleton, and then it finds me any card in my deck.', 'With disguise in Murders at Karlov Manor, a creature comes in face down for three mana. They blocked mine, and it was a Dog Walker, with two dogs.'],
    against: ['If I aim a spell at their Vein Ripper from Murders at Karlov Manor, I have to sacrifice a creature. Then that creature’s death costs me two life as well.', 'No More Lies from Murders at Karlov Manor counters my spell unless I pay three more. I told them I had the three, and they asked to see it.'],
  },
  'Outlaws of Thunder Junction': {
    for: ['With plot in Outlaws of Thunder Junction, I pay for Slickshot Show-Off now and cast it free later. Then all my mana is left for tricks, and each one gives it two more power.', 'Bristly Bill from Outlaws of Thunder Junction puts a counter on a creature whenever I get a land. Later I pay five mana, and he doubles the counters on all my creatures.'],
    against: ['They killed my knight with Shoot the Sheriff from Outlaws of Thunder Junction. It can’t touch Pirates, Rogues or any other outlaw, so that’s what I get for being honest.', 'Three Steps Ahead from Outlaws of Thunder Junction countered my dragon, copied theirs and drew them two cards. It cost them eight mana, and it cost me the game.'],
  },
  'Modern Horizons 3': {
    for: ['Guide of Souls from Modern Horizons 3 gives me energy whenever another creature joins me. Then I spend three, and my smallest cat goes off to fight as an Angel.', 'Phlage, Titan of Fire’s Fury from Modern Horizons 3 deals you three and gives me three, even if it can’t stay. Later it climbs out of my graveyard, and then it can.'],
    against: ['With Nadu, Winged Wisdom from Modern Horizons 3, they get a card for so much as pointing at their own creature. I went out for a pie, and it was still the same turn.', 'I had five good creatures. Then they cast Emrakul, the World Anew from Modern Horizons 3, and all five changed sides before it had even landed.'],
  },
  'Bloomburrow': {
    for: ['With Into the Flood Maw from Bloomburrow, I make you a gift of a Fish, and your best artifact goes back to your hand. Nobody has thanked me for the Fish yet.', 'I love offspring in Bloomburrow. For two more mana, my Pawpatch Recruit brings along a little one just like it, and they both trample.'],
    against: ['Their Heartfire Hero from Bloomburrow got bigger every turn, and at last I killed it. It deals me its power when it dies, and that was nine.', 'Stormchaser’s Talent from Bloomburrow costs them one mana, and they get an Otter. By the time it’s at level three, they get one for every instant and sorcery.'],
  },
  'Duskmourn: House of Horror': {
    for: ['I love the Rooms in Duskmourn: House of Horror. Unholy Annex draws me a card every turn, and with a Demon about, it’s the other side that pays.', 'In Duskmourn: House of Horror, an Overlord can come early and cheap. It’s only a clock for a few turns, but it does its trick on the way in.'],
    against: ['They had Leyline of Resonance from Duskmourn: House of Horror out before the first turn. One mouse and two tricks later, I was putting my coat on.', 'Don’t hit a Screaming Nemesis from Duskmourn: House of Horror. It passes the blow on to you, and then you can’t gain life for the rest of the game.'],
  },
  'Foundations': {
    for: ['My Llanowar Elves are from Foundations, and my grandmother’s are from Alpha. They do just the same, but hers have better stories.', 'My fourth Hare Apparent from Foundations brought three little rabbits along with it. A deck can have any number of them, and I stopped counting at thirty.'],
    against: ['Foundations is good for five years of tournaments, and Day of Judgment is in it. That’s five years of losing all my creatures on the fourth turn.', 'They stopped my best spell with An Offer You Can’t Refuse from Foundations, and gave me two Treasures for it. I was never so rich, or so dead.'],
  },
  'Aetherdrift': {
    for: ['In Aetherdrift, I go up one speed on each of my turns when you lose life. At four, my Burnout Bashtronaut has double strike, and it only cost me one mana.', 'When I discard a card, my Monument to Endurance from Aetherdrift draws me another, makes a Treasure or takes three life from you. It pays to be careless.'],
    against: ['Spectacular Pileup from Aetherdrift destroys all creatures, and all Vehicles, too. I’d crewed everything I had, and there wasn’t a wheel left turning.', 'My Vehicles in Aetherdrift need a crew, and they’d killed the crew. I had three of them parked on the table, and I was run over by an Unswerving Sloth.'],
  },
  'Tarkir: Dragonstorm': {
    for: ['Cori-Steel Cutter from Tarkir: Dragonstorm makes me a Monk when I cast my second spell in a turn. The Monk picks up the Cutter as it lands, and hits you at once.', 'An Omen in Tarkir: Dragonstorm is two cards in one. My Marang River Regent drew me three cards, went back into the deck, and turned up later as a Dragon.'],
    against: ['I can’t cast a thing on their turn, with Voice of Victory from Tarkir: Dragonstorm about. It brought two more Warriors along, and I sat and held my answers.', 'I countered their Stormscale Scion from Tarkir: Dragonstorm, and felt clever. It has storm, so two more Dragons landed anyway, and each made the other bigger.'],
  },
  'Final Fantasy': {
    for: ['I love the Summons in Final Fantasy. My Summon: Bahamut is a Saga and a nine-nine Dragon at once, and it can blow up two things before it leaves.', 'Tifa Lockhart from Final Fantasy costs two mana, and every land I play doubles her power. I got three lands down in one turn, and she hit for eight.'],
    against: ['Vivi Ornitier from Final Fantasy hits me for every spell that isn’t a creature, gets bigger each time, and then makes mana for more. I never got my turn back.', 'Sephiroth, Fabled SOLDIER from Final Fantasy drains me for one whenever another creature dies. If it’s four in one turn, he grows a wing, and it never stops.'],
  },
  'Edge of Eternities': {
    for: ['I love warp in Edge of Eternities. Nova Hellkite comes in early for three mana, hits you for four and leaves, and later on I cast it all over again.', 'Ragost from Edge of Eternities is a lobster who cooks. All my artifacts are Food to him, so he fried my old spaceship and did three damage to you with it.'],
    against: ['I tapped my whole crew to station a ship in Edge of Eternities, and up it went. Then it was their turn, and I had nobody left to block with.', 'I had them down to two life, and they cast The Endstone from Edge of Eternities. Now they’re back at ten at the end of every turn they take.'],
  },
  "Marvel's Spider-Man": {
    for: ['I love web-slinging in Marvel’s Spider-Man. I send a tired Peter Parker home, swing in a hero for less, and next turn Peter brings me another Spider.', 'In Marvel’s Spider-Man, mayhem lets me discard Electro’s Bolt and still cast it that turn, for two mana and not three. My mother calls it littering.'],
    against: ['So many heroes in Marvel’s Spider-Man are called Spider-Man. I said that I’d block Spider-Man with Spider-Man, and we had to start over.', 'Spider-Man No More from Marvel’s Spider-Man turns any creature into a one-one citizen who can’t attack. My dragon works at the post office now.'],
  },
  'Avatar: The Last Airbender': {
    for: ['I love earthbend in Avatar: The Last Airbender. My Forest walks over and hits you, and if you kill it, it comes back and is only a Forest again.', 'You may try to wipe my table. I’ll flash in Appa, Steadfast Guardian from Avatar: The Last Airbender, and he’ll airbend all my creatures out of the way.'],
    against: ['With Badgermole Cub from Avatar: The Last Airbender, every elf of theirs gives twice the mana. I’m on my third land, and they’re on their third giant.', 'They cast Avatar’s Wrath from Avatar: The Last Airbender, and all my creatures blew away. I can buy them back at two mana each, but not on my next turn.'],
  },
  'Lorwyn Eclipsed': {
    for: ['Vivid in Lorwyn Eclipsed counts the colors among my permanents. I had all five out, and Shinestriker drew me five cards.', 'Mutable Explorer from Lorwyn Eclipsed brings a Mutavault along. It’s every creature type itself, so my elves and my goblins both call it family.'],
    against: ['Hexing Squelcher from Lorwyn Eclipsed can’t be countered, and nor can anything they cast after it. My blue deck just sits there and waves.', 'Blight in Lorwyn Eclipsed has you shrink your own creatures. My Gutsplitter Gang wants that every single turn, or I lose three life.'],
  },
  'Teenage Mutant Ninja Turtles': {
    for: ['I love sneak in Teenage Mutant Ninja Turtles. My unblocked rat goes home, Raphael, the Nightwatcher jumps in, and now all my attackers hit twice.', 'With Raphael, Tough Turtle from Teenage Mutant Ninja Turtles out, he hits you for one whenever another creature joins me. I’ve never been so fond of guests.'],
    against: ['Retro-Mutation from Teenage Mutant Ninja Turtles turns any creature into a zero-one Turtle with no abilities. I saved up for my giant, and now I bring it lettuce.', 'Super Shredder from Teenage Mutant Ninja Turtles grows whenever another permanent leaves the battlefield. I ate my one Food, and he’s the one who put on weight.'],
  },
  'Secrets of Strixhaven': {
    for: ['I love the prepared creatures in Secrets of Strixhaven. My Emeritus of Ideation is a five-five flier, and it comes in with an Ancestral Recall ready to cast.', 'I cast Germination Practicum from Secrets of Strixhaven once, and now I get a free copy of it every turn. It’s the only Lesson I’ve ever remembered.'],
    against: ['The schools in Secrets of Strixhaven all talk differently: Repartee, Opus, Infusion, Increment. I came to play cards, and I’ve been given homework.', 'With Silverquill, the Disputant from Secrets of Strixhaven, they gave up a one-one Inkling and copied their spell. I lost two creatures, and they lost a blot.'],
  },
  'Marvel Super Heroes': {
    for: ['Power-up costs less in Marvel Super Heroes on the turn they come in. I wait for seven lands, and my Captain Marvel, Earth’s Protector lands indestructible.', 'Doctor Doom from Marvel Super Heroes brings two three-three Doombots along, and while I still have one of them, he’s indestructible. That’s three bodies on one card.'],
    against: ['If Quicksilver, Brash Blur from Marvel Super Heroes is in their opening hand, he can start on the battlefield. I hadn’t played a land yet, and I was behind.', 'The Serpent Society from Marvel Super Heroes makes me take five poison counters if I point a spell at it. Ten would kill me, so I can afford that once.'],
  },
  'The Hobbit': {
    for: ['Smaug the Magnificent from The Hobbit brings me a Treasure every turn, and when he attacks, he burns you for as many as I have. I’ve never been so careful with money.', 'With storied in The Hobbit, I only need three artifacts, legends or Sagas once. Smash them all afterward, and my Dwarves still have their story.'],
    against: ['I smashed their Getaway Barrel from The Hobbit, and I was proud of it. A creature rolled out, and it was bigger than all of mine.', 'For Gollum, Riddle Master from The Hobbit, they pick odd or even, and they picked even. I had three spells left, all even, and he had a treat for each.'],
  },
  'Reality Fracture': {
    for: ['Everybody in Reality Fracture might have been somebody else. My Liliana the Faultless is a healer for one white mana, and I gain a life whenever a friend joins her.', 'Half of what I cast in Reality Fracture empowers Jace. My Theorist’s Proxy puts three counters on him, which is just what he charges for a card.'],
    against: ['My whole deck does things as it comes into play. Then they paid two mana for Karn, Argent Defender from Reality Fracture, and now it just comes into play.', 'To aim one spell at Emrakul, the Exigent Doom from Reality Fracture, I had to sacrifice three permanents. It worked, and I’d nothing left to win with.'],
  },
}
