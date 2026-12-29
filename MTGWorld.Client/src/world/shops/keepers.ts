// Who keeps the stores, two sorts to a land, and what they have to say. Every store of a sort in a land is kept by one family, which has first names enough to go round.

export interface Keeper {
  /** The last name, or what comes after the first; and the first names, one to a town. */
  family: string
  first: string[]
  /** How they look (art/looks/keepers.ts). */
  look: string
  /** {same} and {cross} are whoever keeps a store of the same sort and of the other in the nearest other town of the land, {sameTown} and {crossTown}, and {hand} whoever helps out here. */
  lines: string[]
}

const W: Keeper[] = [
  { family: 'Pennant of the Guild', first: ['Dame Clarity', 'Dame Honor', 'Dame Prudence', 'Dame Constance', 'Dame Verity', 'Dame Patience', 'Dame Felicity', 'Dame Beatrix', 'Dame Mercy', 'Dame Rosalind'], look: 'guildmistress', lines: [
    'Welcome, duelist. We buy and sell cards here. Boots off the benches, please.', 'Bring me four copies of a card, and I pay extra for the set. One is a keepsake. Four is a plan.',
    'The tournament board is final. Whoever keeps moving their own name up, please stop.', 'Shuffle, let your opponent cut, shake hands. Then begin. We are strict about it here.',
    'My sister {same} keeps the guild hall in {sameTown}. Her tables are longer than mine. We don\u2019t discuss it.', 'Every banner here was won. Except that one. That one is a tablecloth.',
    'You may watch the matches, but quietly. They take it very seriously.', 'A fair price, a fair match, and a fairly good soup at noon.',
    'I have refereed four hundred matches and been thanked twice. Both times by the loser.', 'Buy four copies of a card, and you pay for three. I do like a complete set.',
    'For a tournament, be early. The door shuts when the bell rings, and I ring the bell.', 'A match here once ended with both players dead at the same moment. We still talk about it.'] },
  { family: 'Goldhelm, Steward', first: ['Sir Aldous', 'Sir Bertrand', 'Sir Corwin', 'Sir Dunstan', 'Sir Everard', 'Sir Fulke', 'Sir Godwin', 'Sir Humphrey', 'Sir Ivor', 'Sir Jocelyn'], look: 'steward', lines: [
    'Halt! Who goes th\u2014 oh, a customer. Sorry. Habit.', 'I was a castle guard for thirty years. I sell cards now. It is louder.',
    'That great cup is for the champion. It is so heavy that no champion has taken it home yet.', 'The ropes are there so that nobody helps the players. People always want to help.',
    'I pay extra for four copies of the same card. More than anyone. I do like them in fours.', 'I keep my helmet on indoors. My hair is not what it was.',
    'I once held a bridge alone for three days. Running a tournament is harder.', 'Judge! Ha. No, nobody\u2019s in trouble. I just like saying it.',
    '{cross} keeps the guild hall in {crossTown}. Plenty of tables, but no golden cup.', 'Keep your deck on the table and your sword under it.',
    'I polish the trophies at dawn. Also at noon. It\u2019s mostly polishing, this job.', 'Please don\u2019t sit in the champion\u2019s chair. Win something first.'] },
]
const U: Keeper[] = [
  { family: 'Brackwater', first: ['Marina', 'Coral', 'Ondine', 'Shelly', 'Pearl', 'Sandy', 'Nerissa', 'Lorelei', 'Delphine', 'Muriel'], look: 'tidekeeper', lines: [
    'Mind your step. The floor is planks, and between the planks is the sea.', 'High tide is at four. The floor goes up and down with it. The prices don\u2019t.',
    'Every card here is in a sleeve, because of the damp. You should sleeve yours too.', 'The cards come in by boat, new ones every morning. They\u2019re dry inside, I promise.',
    'You\u2019ll get used to the smell of fish. I\u2019m told there is one. I can\u2019t smell it anymore.', 'We auction three cards a day, over there on the block. My brother has the hammer. He loves that hammer.',
    'The shop flooded in my grandmother\u2019s day. She stood on the counter and kept selling.', 'If you want to buy cheaply, try the auction. If you want to be sure, buy at the counter.',
    'Hold your cards up high as you cross the planks. Higher. There you go.', 'I\u2019d offer you a dry seat, but I\u2019d be lying.',
    'Basic Islands are free here. We have plenty of water already.', 'Some shops have regulars. We have regulars and a tide table.'] },
  { family: 'Oarwright, Gondolier', first: ['Teague', 'Marlow', 'Finnian', 'Wade', 'Pell', 'Corin', 'Brannock', 'Lorcan', 'Hake', 'Davy'], look: 'gondolier', lines: [
    'My counter is a boat, and the shop floats. Hold on to something and have a look at the cards.', 'Lean over and point at the card you want. Don\u2019t fall in.',
    'I sing for free. I stop singing for two coins.', 'The big fish in the tank is called Counterspell. Whatever you do, he doesn\u2019t like it.',
    'I had a shop on dry land once. It was cheaper, but nobody ever sang in it.', 'I dropped a rare over the side once. The fish still has it. He won\u2019t sell.',
    'The auction is over there on the planks. Three cards a day. Raise your hand to bid.', 'My aunt {cross} keeps a shop in {crossTown}, with a proper pier. Everyone tells me about the pier.',
    'Foil cards cost more, but do they shine! Hold one over the water and look.', 'There\u2019s good fishing from the jetty, if you like that. I\u2019ve pulled up cards there. And boots.',
    'You\u2019re drier than my last customer. He was an octopus. He bought sleeves. Eight.', 'Let me row you over to the good cards. There. We\u2019re here.'] },
]
const B: Keeper[] = [
  { family: 'Moulder', first: ['Mr. Ossian', 'Mr. Septimus', 'Mr. Ambrose', 'Mr. Crispin', 'Mr. Lucius', 'Mr. Thelonius', 'Mr. Barnaby', 'Mr. Cuthbert', 'Mr. Erasmus', 'Mr. Phineas'], look: 'pawnbroker', lines: [
    'Welcome. I buy cards and ask no questions. If anyone else asks, you were never here.', 'Every card here has had an owner before you. One was buried for a while. It has come up nicely.',
    'A crease is where the character gets in.', 'The cards in the tray are a third of the price. Some of them are even real. Look closely.',
    'No returns, and no receipts. What you buy from me stays bought.', 'I give a fair price. Ask anyone. Ask the raven. He\u2019s on commission.',
    'Where do my cards come from? They fell off a cart. I was standing right behind it.', 'We never shut. Daylight doesn\u2019t get in here, so it\u2019s all the same to me.',
    'The coffin\u2019s not for sale. It\u2019s occupied. By merchandise. Mostly.', 'You\u2019re welcome to hold a card up to the light, to see if it\u2019s real. I\u2019m afraid there is no light.',
    'I also lend money. I don\u2019t recommend it.', 'My sister-in-law {cross} keeps a cellar like this in {crossTown}. She says she\u2019s the honest one.'] },
  { family: 'Moulder, Widow', first: ['Mrs. Drusilla', 'Mrs. Hester', 'Mrs. Agatha', 'Mrs. Lavinia', 'Mrs. Prunella', 'Mrs. Griselda', 'Mrs. Ottoline', 'Mrs. Sybil', 'Mrs. Winnifred', 'Mrs. Theodora'], look: 'widow', lines: [
    'Come in, dear, you\u2019re letting the dark out.', 'My late husband collected. So did my other late husband. Between them they had a full set.',
    'Every card on those shelves belonged to somebody who owed me money. You may buy them, dear.', 'Tea? It\u2019s only tea. They always ask.',
    'My cards are a little worn, dear. So am I. We\u2019re both still good for years.', 'I never ask where a card came from. I only ask whether anybody is coming after it.',
    'If you hear the clock strike thirteen, never mind it. Somebody pawned it for being wrong.', 'The cards in the tray may be real or fake. I shan\u2019t say which. Look closely before you buy.',
    'Everything in the tray is a third of the usual price, dear. That\u2019s because some of it is fake.', 'You have a kind face. Do be careful with the tray, dear. People with kind faces buy the fakes.',
    'I keep some of the cards in my late husband\u2019s coffin. Do shut the lid when you\u2019ve finished looking.', 'My brother-in-law {cross} keeps a cellar in {crossTown}. He\u2019d charge you more, dear.'] },
]
const R: Keeper[] = [
  { family: 'Cinderbraid', first: ['Magda', 'Dagna', 'Brenna', 'Ruska', 'Kessa', 'Hilda', 'Sigrun', 'Torva', 'Asta', 'Ylva'], look: 'smith', lines: [
    'Table\u2019s hot! Everything\u2019s hot! Hello!', 'Want a pack? Throw dice against me at the anvil! You stake coins, and if you win, you get the pack!',
    'My dice were cast from a dragon\u2019s tooth. Or a cow\u2019s. The man was vague.', 'Keep your deck away from the forge! We lose one a week to the sparks!',
    'Haggling\u2019s fine. Louder, though. I can\u2019t hear you over the bellows.', 'Play fast! That table\u2019s only wood!',
    '{cross}\u2019s shop in {crossTown} has lava through the middle of it. Mine\u2019s the safe one.', 'If you smell burning, that\u2019s normal. If I start running, run.',
    'Got cards to sell? Ask me what sells here! For the right ones I pay well!', 'I love a wager! Dice, duels, which log burns first. Try me at the anvil!',
    'Good morning! In these parts we open with a Lightning Bolt!', 'Come in, sit down, have a duel! Nobody\u2019s ever fallen asleep in my shop!'] },
  { family: 'Slagfoot', first: ['Grob', 'Snikket', 'Fizz', 'Rukk', 'Blim', 'Nub', 'Skaz', 'Trig', 'Wort', 'Zeek'], look: 'goblinsmith', lines: [
    'Welcome welcome! Do not touch orange floor! Orange floor is not floor!', 'Boss is at lunch. I am boss. I am having lunch.',
    'You roll, I roll, somebody shouts. Is best kind of shopping.', 'That is lava! We had door mat. Door mat fell in. We had other door mat.',
    'This card is very strong. I know, because I was hit with it.', 'Prices are what I say. I say them very fast so you must listen.',
    'Bridge is safe! Bridge is nearly safe! Bridge is there!', 'I count your money now. One. Two. Many. Good!',
    'I built this shop with my own hands. And some of cousin\u2019s hands.', 'Is not on fire. Is lit. There is difference. Five coins difference.',
    'You want advice? Attack! Is all my advice.', 'You throw dice with me! You win, you get pack! You lose, I get coins! Is fair, mostly!'] },
]
const G: Keeper[] = [
  { family: 'Bramblewick', first: ['Hazel', 'Rowan', 'Ivy', 'Willow', 'Juniper', 'Holly', 'Briar', 'Myrtle', 'Laurel', 'Sorrel'], look: 'treekeeper', lines: [
    'I don\u2019t take money, dear. We swap. A card of yours for a card of mine.', 'Lay your cards on the scales against the one you want. When it balances, it\u2019s yours.',
    'You climbed all that way! Have an acorn. It\u2019s a free acorn. They\u2019re all free acorns.', 'Every card here was somebody else\u2019s before. Bring me ones you don\u2019t need, and take one you do.',
    'This tree is nine hundred years old. It has had a shop in it for sixty, and it\u2019s getting used to us.', 'Be gentle with that card on the scales. Its last owner was a bear, and it\u2019s been through enough.',
    'Small cards count too, dear. Put three or four of them on the scales together.', 'Have you cards you never play? I\u2019ll take them in exchange for something you will.',
    'Don\u2019t mind the swaying. The shop is up a tree, and there\u2019s a bit of wind.', 'The best swap is one where you both walk off thinking you won.',
    'My cousin {cross} has a shop in {crossTown}, twice as big as mine. I think that\u2019s showing off.', 'If you\u2019re carrying big creatures, stay near the trunk, please. The branch bends.'] },
  { family: 'Oldacorn', first: ['Fennel', 'Linden', 'Cedric', 'Nolan', 'Eamon', 'Alder', 'Barnet', 'Oswin', 'Tobias', 'Wendell'], look: 'forester', lines: [
    'Mind the edge. We\u2019re high up, and there\u2019s no rail.', 'I don\u2019t buy and I don\u2019t sell. I swap. Lay your cards on the scales against one of mine.',
    'See one you like? Offer me a card or two for it. The scales will tell us if it\u2019s enough.', 'I pay a little over for the cards I\u2019m fond of. Ask me what sells here, and bring me those.',
    'If a card of mine has holes in it, that\u2019s the woodpecker. I\u2019ve spoken to him.', 'My scales are fair. I test them every morning with two acorns.',
    'That plank always bends like that. It has never broken. Nearly never.', 'Rare cards weigh more on my scales. So put up a good one, or a handful of small ones.',
    'It\u2019s a long climb, I know. It keeps out people who only want to sell me something.', 'I once swapped my hat for a horse, and the horse for a Hurricane. The card, luckily. I miss the hat.',
    'The leaves turn when they like. The stock turns every morning.', 'No coins on the scales, please. I only take cards.'] },
]
const C: Keeper[] = [
  { family: 'Attendant', first: ['Unit Seven', 'Unit Twelve', 'Unit Forty', 'Unit Nine', 'Unit Three', 'Unit Eleven'], look: 'attendant', lines: [
    'WELCOME, VALUED COIN HOLDER.', 'THE MACHINE IS THE SHOP. I AM THE PERSON WHO APOLOGIZES FOR IT.',
    'IF YOUR CARD IS STUCK, DO NOT SHAKE THE MACHINE. THE MACHINE SHAKES BACK.', 'THE MYSTERY SLOT GIVES A CARD, OR COINS, OR SOMETHING ELSE. IT DOES NOT TELL ME WHICH.',
    'THANK YOU FOR SHOPPING HERE. YOU ARE CUSTOMER NUMBER FOUR.', 'THE BOOTH GRADES YOUR CARD FROM ONE TO TEN. FOR A NINE OR A TEN THE MACHINE PAYS EXTRA.',
    'EXACT CHANGE IS APPRECIATED. INEXACT CHANGE IS ALSO APPRECIATED, AND KEPT.', 'I WAS BUILT TO SMILE. THIS IS IT.',
    'THERE IS ANOTHER UNIT IN ANOTHER TOWN. WE HAVE NEVER MET. WE SEND EACH OTHER BOLTS.', 'YOUR CARDS COME OUT OF THE FLAP BELOW. PLEASE MIND YOUR FINGERS.',
    'THE MACHINE HUMS. THIS IS NORMAL. IF IT STOPS HUMMING, PLEASE LEAVE QUICKLY.', 'THIS SHOP PAYS MORE FOR SOME CARDS THAN FOR OTHERS. PRESS \u201cWHAT SELLS HERE.\u201d'] },
  { family: 'the Mechanic', first: ['Sprocket', 'Gauge', 'Lumen', 'Nickel', 'Beryl', 'Cog'], look: 'mechanic', lines: [
    'I came to fix a hinge on this machine. That was eleven years ago. I run the shop now.', 'The machine sells the cards, love, and I look after the machine. Pick one and turn the handle.',
    'Try the mystery slot, if you like a gamble. It\u2019s mostly cards in there. There are some socks.', 'That booth will grade a card for you. If it says nine or better, the machine pays you well for it.',
    'Hear that rattle? That\u2019s either your card coming down or a loose bolt.', 'The machine wrote me a poem once. It was mostly prices.',
    'Other shops like this have a robot at the counter. Here you get me.', 'I oil the machine, it hums, and out come the cards. That\u2019s the whole job.',
    'If you see a red button, don\u2019t press it. There shouldn\u2019t be one. Come and get me.', 'The mystery slot gave somebody a sandwich last week. We don\u2019t sell sandwiches.',
    'I\u2019ve only ever seen the booth give one ten. We all stood round that card. Someone wept.', 'The booth can tell a fake from a real card. If you\u2019ve bought one by mistake, that\u2019s how you find out.'] },
]

const H: Keeper[] = [
  { family: 'Lintwhistle', first: ['Granny Mab', 'Granny Isolde', 'Granny Wren', 'Granny Peg', 'Granny Flora', 'Granny Una'], look: 'knitter', lines: [
    'Welcome, dear! Please shut the door. The wind blows the cards about.', 'I buy and sell cards here, and I knit in between.', 'The big sheep is called Duchess. She isn\u2019t for sale.',
    'You may sit down as long as you like. You\u2019ll have to hold my wool, though.', 'Every deck I sell comes in a little knitted bag.', 'I\u2019ve been knitting the same scarf for eleven years. It goes out of the window by now.',
    'There\u2019s a hole in your sleeve, dear. I could mend it while you look at the cards.', 'My mother opened this shop, and she taught me how to knit and how to block.', 'It\u2019s a windy land, so people come in to get warm, and then they buy something.',
    'I keep the good cards in the case, and the good biscuits behind it.', 'If the lamps swing, it\u2019s only the wind.'] },
  { family: 'Threadgold', first: ['Hamish', 'Angus', 'Murdo', 'Fergus', 'Lachlan', 'Rory'], look: 'winder', lines: [
    'Hello! I sell cards, and I wind wool. The big ball took me thirty years.', 'Please don\u2019t lean on the ball of wool. It rolls.', 'I\u2019ll give you a fair price for your cards, and a pair of socks if you sell ten.',
    'My aunt has a sheep in her shop. I only have the wool.', 'Cards are at the front of the shop, and socks are at the back.', 'It\u2019s quiet today. The wind keeps people at home.',
    'If your deck isn\u2019t working, take it apart and begin again. It\u2019s the same with scarves.', 'We had a moth in here once. It was a very bad week.', 'Mind the thread on the floor. I\u2019ve tripped over it myself.',
    'I started the ball when I was a boy, with one sock.', 'You can touch the wool. Please don\u2019t touch the cards with sticky fingers.'] },
]
const F: Keeper[] = [
  { family: 'Spadeworthy', first: ['Doctor Ilse', 'Doctor Petra', 'Doctor Amara', 'Doctor Sunniva', 'Doctor Odile', 'Doctor Brigid'], look: 'digger', lines: [
    'Welcome to the dig! We sell cards, and we also dig for them.', 'Please walk around the hole. Somebody falls in every week.', 'The big card in the pit is the oldest one that anybody has found.',
    'I came here to dig up old bones, and I found cards. So I opened a shop.', 'Some of my cards are a little sandy. I take something off the price for that.', 'The camel at the window isn\u2019t mine. He just likes to watch.',
    'I pay well for old cards. Bring me anything with a white border.', 'Use a brush, never a shovel. That\u2019s the first rule of digging.', 'The deeper we dig, the older the cards are.',
    'The table is a giant\u2019s bone. It was the only thing here that was flat.', 'It\u2019s cooler in here than outside, so stay as long as you like.'] },
  { family: 'Quillon, Late of the Dig', first: ['Old Barnabus', 'Old Hezekiah', 'Old Solomon', 'Old Ezra', 'Old Phineas', 'Old Cornelius'], look: 'waterman', lines: [
    'I dug for cards here, and I found water. So now I have a shop with a pool.', 'You may put your feet in the pool. The frog doesn\u2019t mind.', 'The packs hang in the palm tree to keep them dry.',
    'The frog came with the water. He was here before the shop was.', 'Everybody who buys a card gets a cup of water. Out here, that\u2019s worth something.', 'I used to dig for cards. Selling them is much easier on the back.',
    'This is the only water for miles, so sooner or later I meet everybody.', 'There\u2019s sand in some of the boxes. Those cards are cheaper.', 'Another shop in this land has a camel. I have a frog.',
    'Hang your hat on one of the big ribs. We have plenty of them.', 'If you see another pool out in the desert, it\u2019s probably not really there.'] },
]
const M: Keeper[] = [
  { family: 'Sprocket', first: ['Winifred', 'Agatha', 'Mildred', 'Edith', 'Harriet', 'Beatrice'], look: 'postmistress', lines: [
    'Welcome to the sorting office! We sort cards, and we sell them too.', 'The machine sorts the cards, and I sell them. It works very well.', 'The train brings new cards every day at a quarter past ten.',
    'The train driver is a cat. He\u2019s very good at it.', 'There\u2019s a drawer here for every card. If you can\u2019t find one, ask me.', 'A card with no color came in once. The machine stopped for an hour.',
    'I weigh every parcel. The heavy ones are usually books.', 'Please don\u2019t put your sandwich in the machine. Somebody always does.', 'If you want to sell cards, put them on the counter, and I\u2019ll count them.',
    'I also keep lost letters here. Nobody has written to you, I\u2019m afraid.', 'It\u2019s loud in here. After a week you don\u2019t hear it any more.'] },
  { family: 'Ratchet', first: ['Cornelius', 'Ignatius', 'Thaddeus', 'Archibald', 'Leopold', 'Montague'], look: 'sorterman', lines: [
    'Good day! I look after the machine, and I sell what comes out of it.', 'Keep your sleeves away from the wheels, please.', 'I oil the machine every morning at six. Then I have my tea.',
    'That grinding noise is normal. If the machine starts to whistle, step back.', 'The machine sorts white, blue, black, red and green. I do the rest by hand.', 'I can mend nearly anything, but I can\u2019t mend a bent card.',
    'I built the train out of an old clock. That\u2019s why it\u2019s always on time.', 'My sister has the other sorting office. Hers is quieter.', 'Do you want to buy or to sell? Either is fine with me.',
    'The machine made a mistake once, three years ago. It still feels bad about it.', 'The boiler keeps the shop warm, and the tea too.'] },
]

/** By the land's number, for each of its two sorts of store. */
export const KEEPERS: Record<number, Keeper[]> = { 0: W, 1: U, 2: B, 3: R, 4: G, 5: H, 6: F, 7: M, 8: C }

/** What the stores of a land are called, one to a town. */
export const NAMES: Record<number, string[]> = {
  0: ['The Long Table', 'The Squared Deck', 'Banner & Bracket', 'The Fair Shuffle', 'First Strike Hall', 'The Fourth Copy', 'Good Order', 'The Sunday Guild', 'Vigilance House', 'The Honest Cut', 'Dawn & Discard', 'The Tidy Sideboard', 'Bannerman\u2019s', 'The Upright Pile', 'Round Four', 'The Polished Coin', 'The Third Bell', 'Match Slip House', 'The Sworn Deck'],
  1: ['Low Tide Lots', 'The Damp Sleeve', 'Going, Going, Gull', 'The Drawn Card', 'Third Time Tide', 'The Floating Counter', 'Untapped Islands', 'Bubble & Bid', 'The Leaky Vault', 'Deep Draw', 'The Second Wave', 'Barnacle & Sons', 'The Bottled Bid', 'Neap & Spring', 'The Dry Shelf', 'Anchor Lots', 'The Patient Pearl', 'Ebb & Auction', 'The Seventh Card'],
  2: ['No Questions', 'The Second Owner', 'Moulder\u2019s', 'The Graveyard Shift', 'Slightly Foxed', 'The Back of the Cart', 'Lost & Pawned', 'The Bent Raven', 'Unclaimed', 'Three Bronze Balls', 'The Quiet Drawer', 'Nearly New', 'The Late Mr. Moulder', 'Candle & Ledger', 'The Spare Key', 'Good as Gone', 'The Long Loan', 'Previously Loved', 'The Last Offer'],
  3: ['Hammer & Dice', 'The Hot Table', 'Haste Makes', 'The Singed Corner', 'Burnt Commons', 'Anvil Odds', 'Double or Cinders', 'The Smoking Deck', 'Sparks & Sons', 'First to Shout', 'The Loud Table', 'Cinder & Coin', 'The Scorched Sleeve', 'Tongs & Tokens', 'The Quick Attack', 'Ember Lots', 'The Dented Die', 'Spitfire Singles', 'The Last Match'],
  4: ['The Swapping Bough', 'Leaf for Leaf', 'The Mossy Binder', 'Up & Over', 'Fair Branch', 'The Turning Leaf', 'Nest of Commons', 'Acorns Accepted', 'The Long Climb', 'Root & Trade', 'The Hollow Counter', 'Bark & Barter', 'The Second Ring', 'Fern & Foil', 'The Low Branch', 'Moss Has It', 'The Green Ledger', 'Bramble Lots', 'The Tall Stack'],
  5: ['Knit One, Draw Two', 'The End of the Thread', 'The Warm Deck', 'Purl & Priority', 'The Woolly Mulligan', 'Dropped Stitches', 'The Spare Button', 'Heather & Holo', 'The Long Scarf', 'Wool Over Coin'],
  6: ['The Dig', 'The Frog Has a Lease', 'Card Strata', 'Bones & Boosters', 'The Third Layer', 'Mint Under Sand', 'The Dry Layer', 'Sift & Sort', 'The Salted Shelf', 'Pan & Pick'],
  7: ['Sorting Office No. 1', 'The Ten-Fifteen', 'Cogs & Commons', 'The Right Drawer', 'Sprocket\u2019s', 'Platform Two', 'The Left Drawer', 'Belt & Binder', 'The Greased Wheel', 'Return to Sender'],
  8: ['Slot Seven', 'Insert Coin', 'The Flap', 'Vend 8', 'Push to Begin', 'Exact Change', 'Button Three', 'The Hopper', 'Out of Order, Mostly', 'The Second Slot', 'Coins Only'],
}
