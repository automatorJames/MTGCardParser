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
}
