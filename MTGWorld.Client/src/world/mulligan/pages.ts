/**
 * The Daily Mulligan, the towns' newspaper, which reports the player's own doings, badly. Only the words are here.
 *
 * The blanks, in braces, for whoever fills them. Everywhere:
 *   {player}  the player's name
 *   {town}    the town whose stand the paper is on
 * In a story, besides those, what BLANKS says its happening has:
 *   {foe}     whom it was with: a creature or a guardian by its name, without an article; in a draft or a tournament, the townsfolk's name of
 *             whoever they met last; in a robbery, the robber
 *   {card}    the card it was about: the one won, lost, found, bought or sold; in a draft, the player's first pick
 *   {turns}   how many turns the duel took
 *   {life}    the life the player had left
 *   {count}   how many, in figures and always two or more: wins or losses in a row, falls in the day
 *   {price}   coins: what was paid, or for a card won or lost, what it's worth
 *   {worth}   coins: what the shop asks for a card that was sold to it
 *   {title}   a guardian's title
 *   {place}   where, with its article if it has one, as in the middle of a sentence: "the Upper Pass", "the Sunken Vault"
 *   {set}     the name of a set
 *   {deck}    what the player calls the deck they played in a tournament
 *   {bounty}  a bounty's title, without quotation marks or a period
 *   {loss}    what a robber took: "40 coins", or a card's name
 *   {winner}  the color that took a patch of land, as "Green"
 *   {loser}   the color that lost it
 */
export type Blank = 'player' | 'town' | 'foe' | 'card' | 'turns' | 'life' | 'count' | 'price' | 'worth' | 'title' | 'place' | 'set' | 'deck' | 'bounty' | 'loss' | 'winner' | 'loser'

/** What each happening has to tell, besides {player} and {town}. */
export const BLANKS = {
  duelWon: ['foe', 'card', 'turns', 'life'],
  duelLost: ['foe', 'card', 'turns'],
  streak: ['foe', 'count'],
  slump: ['foe', 'count'],
  cardWon: ['foe', 'card', 'price'],
  cardLost: ['foe', 'card', 'price'],
  guardian: ['foe', 'title', 'place'],
  lodger: ['foe', 'title', 'place'],
  newSet: ['set'],
  newTown: [],
  chest: ['card', 'place'],
  falls: ['count'],
  idle: [],
  draftWon: ['foe', 'card', 'set'],
  draftLost: ['foe', 'card', 'set'],
  cupWon: ['foe', 'deck'],
  cupLost: ['foe', 'deck'],
  bounty: ['bounty', 'price'],
  robbery: ['foe', 'loss'],
  robberCaught: ['foe'],
  patch: ['place', 'winner', 'loser'],
  bought: ['card', 'price'],
  sold: ['card', 'price', 'worth'],
} as const satisfies Record<string, readonly Blank[]>
export type Happening = keyof typeof BLANKS

export interface Story {
  when: Happening
  /** The least a number must be for the story to be told. */
  needs?: Partial<Record<Blank, number>>
  /** For a guardian's: told only of one at a pass, or only of one in a keep. */
  home?: 'pass' | 'keep'
  headline: string
  body: string
}

export const STORIES: Story[] = [
  { when: 'duelWon', headline: '{foe} Loses to Local Person', body: '{player} beat {foe} in {turns} turns on Tuesday. It wasn’t Tuesday, but our sports correspondent had already written the word and was pleased with it.' },
  { when: 'duelWon', headline: 'Crowd of One Goes Wild', body: 'A sheep watched {player} defeat {foe}, and is thought to have followed most of it. “I don’t believe she understood the stack,” said the farmer, “but then neither do I.”' },
  { when: 'duelWon', headline: '“I Wasn’t Trying,” Says {foe}', body: 'Beaten by {player}, who had {life} life to spare, {foe} told this paper that the sun was in the way. We have written to the sun. It hasn’t denied it.' },
  { when: 'duelWon', headline: 'Shouting Heard; Cards Suspected', body: 'Residents complained of cries of “Ha!” from the direction of {foe}. It was {player}, winning. The Watch asks that any further Ha be kept indoors after eight.' },
  { when: 'duelWon', headline: '{card} Won, Wiped on Sleeve', body: 'It was taken from {foe} after {turns} turns and a short dispute about whose turn it had been. This paper has looked into it. It was the other one’s.' },

  { when: 'duelLost', headline: '{player} Ahead for a While', body: '{player} lost to {foe} in {turns} turns, but was ahead for most of the second. It was a very good second turn. Those who saw it are still talking about it, quietly.' },
  { when: 'duelLost', headline: '{foe} Good at Cards, It Emerges', body: 'It took {player} only {turns} turns to find this out on behalf of us all. A plaque is being considered. The budget allows for a small plaque, or a large nail.' },
  { when: 'duelLost', headline: 'Experts: “Should Have Blocked”', body: 'Three men on the wall outside the inn have been over {player}’s defeat by {foe}, and would each have won it. None of them owns any cards. One owns the wall.' },
  { when: 'duelLost', headline: '{card} Has New Address', body: 'It left with {foe} after a duel of {turns} turns. {player} asks us to say that it likes to be kept dry, and that it’s used to being near the top.' },
  { when: 'duelLost', headline: 'Loser Gracious, Then Audible', body: '{player} shook hands with {foe}, thanked them for the game, walked behind a hill, and was heard in three parishes. The hill has asked not to be named.' },

  { when: 'streak', headline: '{count} in a Row for {player}', body: 'Our sports correspondent learned to count to {count} for the occasion. He asks {player} for a day’s notice before the next one, and for the use of a finger.' },
  { when: 'streak', headline: 'Can Nobody Stop {player}?', body: 'After {count} wins running, this paper asked around. The baker can’t. The Watch would rather not. The well says that it’ll think about it.' },
  { when: 'streak', needs: { count: 5 }, headline: 'Creatures Asked to Form a Line', body: 'With {count} straight wins for {player}, the latest over {foe}, the wild has begun to give out numbered tickets. A bear holding number nine would like to swap.' },
  { when: 'streak', needs: { count: 4 }, headline: 'Winning Moved to Page Two', body: '{player} has won again, making {count}. Page two had been promised a flood. It’s being brave about it, and asks only that somebody, some time, think of page two.' },

  { when: 'slump', headline: 'Handshake Praised', body: 'After {count} defeats in a row, {player} is said by {foe} to have the best handshake on the road: firm, dry, and by now very well practiced.' },
  { when: 'slump', headline: 'Cards “May Be Upside Down”', body: 'So says {player}, after {count} losses. The card shop has had a look at them. They’re the right way up. The shop was very gentle about it.' },
  { when: 'slump', headline: 'Pie Left on Doorstep', body: 'It was for {player}, and nobody had signed it. Under the pie was a note that said “{count} isn’t so many.” Would {player} please bring back the dish.' },
  { when: 'slump', headline: 'Luck Lost Between Here and Mill', body: 'It’s brown, about so high, and answers to nothing. If found, it should go to {player}, who has been without it for {count} duels and is being very good about it.' },

  { when: 'cardWon', needs: { price: 60 }, headline: 'Card Is Real, Owner Finds', body: '{player} took {card} from {foe} and has since asked eleven people to look at it. We were the ninth. It’s very nice. The tenth said the same, but with feeling.' },
  { when: 'cardWon', needs: { price: 60 }, headline: '{player} Walks Home Differently', body: 'Carrying {card} does that. Witnesses describe small steps, both hands, and no jumping. A puddle was gone around. It wasn’t a deep puddle.' },
  { when: 'cardWon', headline: '{foe} Denies Ever Having Card', body: 'Asked about {card}, lost on Monday to {player}, {foe} stared out of the window for some time. There was no window. We were in a field.' },
  { when: 'cardWon', needs: { price: 60 }, headline: '{price} Coins in One Pocket', body: 'That’s the worth of {card}, lately moved to the pocket of {player}. We asked the pocket how it was bearing up. It has a small hole in it. We thought they should know.' },

  { when: 'cardLost', headline: '{card}: An Appreciation', body: 'It was with {player} from the start, or near it, and turned up mostly when there was no mana for it. It isn’t dead. It’s at {foe}’s, and may be sent cards.' },
  { when: 'cardLost', needs: { price: 60 }, headline: '{town} Observes a Minute’s Silence', body: 'It was held for {card}, late of {player}’s deck, and was broken after fifty seconds by a goat. The goat had not known the card personally.' },
  { when: 'cardLost', needs: { price: 60 }, headline: '{foe} Comes into Money', body: '{player} lost {card}, worth {price} coins, and {foe} has since been seen in a new scarf. There’s no law against scarves. This paper has checked.' },
  { when: 'cardLost', headline: '“Only a Card,” Says {player}', body: '{player} says that it was only {card}, that there are others, that it’s nice to have the room, and that the smoke in here is terrible. There’s no smoke in here.' },

  { when: 'guardian', home: 'pass', headline: 'Gate Open; Draft Expected', body: '{player} has beaten {foe}, and the way at {place} is open for the first time since anyone was paid to shut it. Residents should put something heavy on their hats.' },
  { when: 'guardian', headline: '{foe} Beaten Fair, If Not Square', body: 'The guardian, who began with more of everything and said so, ended with less. {player} wouldn’t tell us how it was done, and then told four people, with gestures.' },
  { when: 'guardian', home: 'pass', headline: 'What Lies Past {place}', body: 'It’s more road. “We’d always wondered,” said a couple from {town}, who had packed for a lifetime and were home for supper. They thank {player}, and have a lot of sandwiches.' },
  { when: 'guardian', headline: '{foe} to Keep the Title', body: 'Though beaten by {player}, {foe} will go on being “{title}.” It’s on the door, the hats and the spoons, and nobody has the heart to do the spoons again.' },
  { when: 'guardian', home: 'keep', headline: 'Upset at {place}; Soup Cold', body: '{player} beat {foe} in the great hall, between the soup and the fish. The court didn’t know who was now in charge of dessert, and has eaten it.' },

  { when: 'lodger', headline: '{foe} Moves Out', body: '{player} has beaten {foe}, who cheated all the way through and still lost. The room is now to let. It comes with an empty trove and a smell.' },
  { when: 'lodger', headline: 'Who Was {foe}?', body: 'Nobody had heard of {foe}, “{title},” until {player} won. Now everybody at the inn says they always knew. The rent had not been paid in years.' },
  { when: 'lodger', headline: 'Trove Opened at {place}', body: '{player} got past {foe} and into the trove. The court is asking how long there had been a trove. {foe} left by the back door, and has asked for the deposit.' },
  { when: 'lodger', headline: '{foe} Demands a Rematch', body: '{foe} says {player} only won because of the cards, the luck and the playing. There will be no rematch. {foe} was last seen carrying two suitcases down the hill.' },

  { when: 'newSet', headline: '{set} Is Out', body: 'The crier announced it, then the shop did, and then a boy who had been told not to. It’s {player}’s doing. The shop opens at nine. The line opened at four.' },
  { when: 'newSet', headline: 'New Cards Smell Nice, Says Reader', body: '{set} has reached {town}, thanks to {player}. A reader who put her whole face in a pack reports ink, glue, and something like June. She’s been asked to buy the pack.' },
  { when: 'newSet', headline: 'Unfamiliar Beasts on Road', body: 'They came in with {set}, and {player} is said to know how. Farmers are to treat them just as they did the old ones, from the far side of a hedge.' },
  { when: 'newSet', headline: 'Old Cards “Don’t Mind”', body: 'With {set} in every window, we went to ask the old cards how they felt. They were face down. {player} is asked to look in on them now and then.' },

  { when: 'newTown', headline: 'Stranger in Town; Nobody Stares', body: '{player} came to {town} and was not stared at by the baker, the smith, two weavers, and some forty others who had come out specially not to.' },
  { when: 'newTown', headline: '{town} Discovered', body: '{player} has found {town}, which had been getting along without it for three hundred years. We hear it’s “bigger than it looks,” and would like a word with whoever said how it looks.' },
  { when: 'newTown', headline: 'Visitor Jumps Over Well', body: 'It took {player} under a minute. They all do it. The well keeps a list, and gives marks. It gave this one a six, and says the landing was mostly luck.' },
  { when: 'newTown', headline: 'Population Up by One', body: 'The sign outside {town} has been repainted for {player}. The painter asks how long they’re staying, as it’s the same price to paint it back, and he’s up the ladder now.' },

  { when: 'chest', headline: 'Chest Turns Out to Be Chest', body: '{player} opened one in {place}, and it didn’t bite, sing, or explain itself. This is so rare nowadays that we’ve put it in the paper. {card} was in it.' },
  { when: 'chest', headline: 'Owner of Chest Sought, Quietly', body: 'On finding {card} in {place}, {player} at once called out, “Does this belong to anyone?” A moth who was present describes it as a whisper.' },
  { when: 'chest', headline: '{card} Out After Long Sit', body: 'It had been in a box in {place} since before this paper was founded. Asked how it felt, it caught the light. {player} said “Ooh.” That was the interview.' },
  { when: 'chest', headline: 'Squeak Traced to {place}', body: 'It was a hinge, with {player} at one end of it and {card} at the other. The hinge has been oiled, and now nobody in {town} can get to sleep.' },

  { when: 'falls', headline: '{player} Falls Over Again', body: 'That’s {count} times, by our count, and we had a good seat. The seat will be free tomorrow, from ten. Bring a cushion, and don’t shout advice.' },
  { when: 'falls', needs: { count: 3 }, headline: 'Road Cleared of All Blame', body: 'An inquiry into why {player} fell {count} times has found that the road was where it always is. The road was represented by a stone, which spoke well.' },
  { when: 'falls', needs: { count: 4 }, headline: 'Falling: Is It Catching?', body: '{player} has gone down {count} times, and on Thursday the baker tripped as well. The healer says that it isn’t catching, and that we may come down off the table.' },
  { when: 'falls', needs: { count: 5 }, headline: 'Root Says It Was Asleep', body: 'After {count} falls, {player} has blamed the cloak, the boots, a wind that nobody else felt, and a root. The root has never seen {player} before in its life.' },

  { when: 'idle', headline: 'Nothing Happens in {town}', body: 'It happened at about noon, near the well, and went on until dark. {player} was there for all of it, and says that one had to be.' },
  { when: 'idle', headline: 'World Not Saved; Weather Fine', body: '{player} took the day off, and no creature was dueled. Several had already got dressed for it. This paper would like to say that they looked very nice.' },
  { when: 'idle', headline: '{player} Sits; Does It Well', body: 'Our correspondent followed {player} all day and reports a sit, a look at a cloud, and a second sit. He asks to be kept on this story.' },
  { when: 'idle', headline: 'Idle Day Costs {town} Nine Coins', body: 'The card shop puts its loss at nine coins, one bun, and a chat that it had been looking forward to. Would {player} please stop by tomorrow, if only for the chat.' },

  { when: 'draftWon', headline: 'Seven Beaten at Round Table', body: '{player} won the {set} draft. The other seven each say that they were passed nothing good. As they passed it to one another, we’re looking into where it went.' },
  { when: 'draftWon', headline: '{card} Taken First, Sat On', body: 'It came out of the first pack, and {player} sat on it for safety and went on to win the {set} draft. The judges ask that in future all cards be kept on the table.' },
  { when: 'draftWon', headline: '{foe} Second, Leaves with Chair', body: '{player} won the final of the {set} draft. {foe} had gone before the prizes were given out. The chair wasn’t a prize, and is needed for Wednesday.' },
  { when: 'draftWon', headline: 'Champion Has Crumbs on Sleeve', body: '{player} won the {set} draft on {card}, nerve, and five of the free buns. There were eight buns. We’ve heard from the other seven players about the buns.' },

  { when: 'draftLost', headline: '{player} Had a Plan', body: 'The plan was {card}, and then more like it. There weren’t more like it. {foe} had all of them, two seats along, and says hello.' },
  { when: 'draftLost', headline: '{foe} Ends {player}’s Draft', body: 'All that {player} needed was a land, and there were three turns to find it in. The land has since been found. It was next.' },
  { when: 'draftLost', headline: 'Everyone a Winner but Seven', body: 'The {set} draft had one winner, and it wasn’t {player}. The seven have started a club. It meets on Thursdays, and so far it has been mostly about mana.' },
  { when: 'draftLost', headline: '“It Was the Packs,” Says Drafter', body: 'We took {player}’s {set} packs to an expert. He put on his glasses, laid out every card, and was a long time over it. “No,” he said.' },

  { when: 'cupWon', headline: 'Deck Wins Tournament', body: 'A deck called {deck} has won three matches in one afternoon. {player} was holding it at the time, and is thought to have helped.' },
  { when: 'cupWon', headline: '{foe} “Had It on the Board”', body: 'So we were told after the final, which {player} won. We went to see the board. It was a very good board. It was one turn short.' },
  { when: 'cupWon', headline: 'Champion Asked for Deck List', body: '{player} won with {deck}, and wrote the list down for us. It has been printed on page nine. This paper has eight pages, and we apologize.' },
  { when: 'cupWon', headline: 'Trophy Too Large for Door', body: 'The tournament went to {player}, and the trophy went back to the shop. The winner was given something flat and shiny instead, which fits through most doors.' },

  { when: 'cupLost', headline: '{deck} “Better Than It Looked”', body: '{player} explained to us how close it was, match by match and then turn by turn. We missed the last coach home. It was close.' },
  { when: 'cupLost', headline: '{foe} Shakes Hand, Wins', body: 'It was a firm handshake, and {player} thinks it was meant to be. The judges have looked into it. They found it firm.' },
  { when: 'cupLost', headline: 'Sideboard Card Found in Pocket', body: 'It would have won the match. {player} came upon it while looking for a pencil to write down the score.' },
  { when: 'cupLost', headline: 'Eight Enter, One Wins', body: '{player} wasn’t the one. Our reporter went on to do the sum for a tournament of sixteen, and says it gets worse.' },

  { when: 'bounty', headline: 'Gap Seen on Notice Board', body: '“{bounty}” is done, and {player} has the {price} coins. Where the notice hung there’s now a pale square, which people stop to read. It’s thought to be about cheese.' },
  { when: 'bounty', headline: 'Job Done; Town Unsure What Job', body: '{player} came to be paid for “{bounty}.” The clerk nodded the whole way through, handed over {price} coins, and has since asked us what it was about.' },
  { when: 'bounty', headline: 'Coins Counted, Bitten', body: '{player} was paid {price} coins for “{bounty}” and bit one to see if it was real. It was chocolate. It was the clerk’s lunch, and has been replaced with a coin.' },
  { when: 'bounty', headline: 'Hero Needed; {player} Available', body: '“{bounty}” had been on the board for weeks, while larger people read it and remembered an errand. {player} can’t have had an errand. {town} is grateful.' },

  { when: 'robberCaught', headline: 'Robber Robbed of Dignity', body: '{foe} went out last night to meet the public and met {player}. The dents were counted at the station, and there was a round of applause at eleven.' },
  { when: 'robberCaught', headline: '{foe} Sits Down Suddenly', body: 'It was not the plan, a friend says. {player} was struck at, stepped aside, and struck back. The friend has asked not to be named, and is called Kevin.' },
  { when: 'robberCaught', headline: 'Road Safe Until Further Notice', body: '{player} has given {foe} a good hiding, after which {foe} did some good hiding too, in a hedge. People may walk home tonight. They had better not dawdle.' },
  { when: 'robberCaught', headline: 'Crime Doesn’t Pay, Says {foe}', body: 'It used to, and quite well, until {player} came along the road with a lantern. {foe} is thinking of going into cheese.' },
  { when: 'robbery', headline: 'Robber Thanks {player}', body: 'The takings were {loss}. A note left at the scene, in a good clear hand, says that it was a pleasure, and asks which evenings {player} is usually out.' },
  { when: 'robbery', headline: '{foe} Wanted; Described as Fast', body: '{player} was relieved of {loss} after dark. The Watch is looking for {foe} everywhere that has a fire and a chair, and will be thorough.' },
  { when: 'robbery', headline: 'Night Was Dark, Says Victim', body: '{player}, who is out {loss}, told us that it was dark and then it was sudden. The inn at {town} wishes it known that it has beds, a door, and a bolt for the door.' },
  { when: 'robbery', headline: 'Crime Up by One', body: 'There was a robbery last night, and that makes one. {player} is missing {loss}. Whoever has it is asked to feel bad, by Friday if possible.' },

  { when: 'patch', headline: '{winner} Takes {place}', body: 'It was {loser} when people went to bed. Residents may hand in their old flags at the back door of the castle and collect the new ones at the front. Bring your own stick.' },
  { when: 'patch', headline: 'Border Moves in the Night', body: 'A farmer at {place} lay down in {loser} country and got up in {winner}. He hasn’t told the cows, and would be obliged if readers kept their voices down near the gate.' },
  { when: 'patch', headline: '{loser} Leaves, Forgets Umbrella', body: 'The garrison marched out of {place} at dawn just as {winner} was marching in. There was only the one gate, and it was awkward. The umbrella is at our office.' },
  { when: 'patch', headline: 'New Banner, Same Pole', body: 'It’s {winner} now at {place}, where it was {loser}. We spoke to the pole, which has flown both eleven times. It has no opinion, but would love a new rope.' },

  { when: 'bought', headline: 'Card Sold; Till Has to Be Helped', body: '{player} paid {price} coins for {card}. The shop at {town} hadn’t opened its big drawer since the wedding, and it took two customers and some butter.' },
  { when: 'bought', needs: { price: 200 }, headline: 'Could Have Had a Cow', body: 'For {price} coins one gets a cow, a gate, and most of a second cow. {player} bought {card}. Two cow owners asked to see it, and went home quiet.' },
  { when: 'bought', headline: '{player} on Soup for a Week', body: 'The soup is explained by {card}, bought for {price} coins. Neighbors say that the card is propped against the pepper at every meal, and that the two seem happy.' },
  { when: 'bought', headline: 'Shop Sees Off {card}', body: 'It had been in the case for so long that it had a birthday. {player} paid {price} coins. The shopkeeper wrapped it twice, and asked if it would be all right to write.' },

  { when: 'sold', headline: 'Bargain of the Week Was Theirs', body: '{player} let {card} go for {price} coins. The shop has it in the window at {worth}, beside a very small sign that says “thank you.”' },
  { when: 'sold', headline: '{card} Goes for Price of Lunch', body: 'It was {price} coins, and not a good lunch. {player} says that it was only gathering dust. The shop has since sold the dust.' },
  { when: 'sold', headline: 'Shop Shuts Early to Celebrate', body: 'The shopkeeper wouldn’t say why. We know only that {player} had just sold {card} for {price} coins, and that dancing was seen through the blind, by one person, with a broom.' },
  { when: 'sold', headline: 'Money Isn’t Everything', body: '{player} sold {card}, worth {worth} coins, for {price}, and bought a bun. “It’s a good bun,” {player} told us, and looked at it for some time.' },
]

/** A forecast, for the towns of one land (its place in REGIONS), or for any town if it names none. */
export interface Weather { region?: number; text: string }

export const WEATHER: Weather[] = [
  { region: 0, text: 'Sun, as ordered. Marshal Reveille had no difficulty in raising it, and will take questions at five in the morning.' },
  { region: 0, text: 'Bright, with larks. Those trying to sleep may write to the larks, care of this paper.' },
  { region: 1, text: 'Rain, then wet. Those who are damp already needn’t do anything.' },
  { region: 1, text: 'Fog. If you can read this, it’s lifting.' },
  { region: 2, text: 'Gloom, with glowing patches. The patches are mushrooms. Please don’t lick the weather.' },
  { region: 2, text: 'Mist until midday, when it gets up and goes somewhere. Nobody has followed it. Nobody is going to.' },
  { region: 3, text: 'Light ash, which is to be called snow in front of the Duchess.' },
  { region: 3, text: 'Thunder at three. It’s only the minotaurs. It’ll have said sorry by four.' },
  { region: 4, text: 'It’s been raining in the treetops since Monday, and should reach the ground by the weekend.' },
  { region: 4, text: 'A clearing is expected later on. It was here yesterday, but it moves.' },
  { region: 5, text: 'Windy. All three of the heath’s hats are in use. Please have them back to the scarecrow by dark.' },
  { region: 5, text: 'Wind from all four sides, meeting at the scarecrow. He asks for a second pole.' },
  { region: 6, text: 'Flat.' },
  { region: 6, text: 'Clear. You’ll see the rain coming on Wednesday. It gets here on Friday.' },
  { region: 7, text: 'Oily drizzle. Whatever squeaked on Monday won’t by Tuesday, grandfathers included.' },
  { region: 7, text: 'Steam at noon from the big wheel, and then a whistle. We don’t know who it’s whistling for. We go and stand there anyway.' },
  { region: 8, text: 'There is weather, but it hasn’t been switched on.' },
  { region: 8, text: 'Overcast, or else somebody has left the lid on.' },
  { text: 'Much as yesterday, but somebody has moved it a little to the left.' },
  { text: 'Fine, apart from the bit over the inn, which has been spoken to.' },
  { text: 'Snow on high ground. The high ground was told on Tuesday and has had time to find its hat.' },
  { text: 'Our weather frog climbed the ladder, looked out, came back down, and packed. We’ve brought in the washing.' },
  { text: 'Showers, mostly on {player}.' },
  { text: 'Dry at first. Then the picnic.' },
  { text: 'One cloud over {town}, in the shape of a duck. After lunch, a larger duck.' },
]

export interface Ad { title: string; body: string }

/** Small ads. Some answer one another, so if the paper keeps an order from one day to the next, this is it. */
export const ADS: Ad[] = [
  { title: 'Lost', body: 'Goat. Answers to Duke. Bites. Reward.' },
  { title: 'For sale', body: 'Ladder, eleven rungs. One owner, who’s still up there. Buyer to discuss.' },
  { title: 'Personal', body: 'To the person who smiled at me on the bridge: there was a plank out. I was trying to say.' },
  { title: 'For sale', body: 'Crystal ball. It goes on Tuesday, to a man in a green coat. No other callers, please, as it’ll only upset him.' },
  { title: 'Found', body: 'Goat. Doesn’t answer to anything. Has bitten me. No reward wanted, only come soon.' },
  { title: 'Lost', body: 'Thermos. Dented, plaid, whistles. Of no value to anyone who hasn’t been rained on beside it. The Naturalist, care of this paper.' },
  { title: 'Wanted', body: 'Shadow, to share nights. Some looming. Apply to P. Smalls, the Narrows. Please don’t mention this to Gregory.' },
  { title: 'Personal', body: 'Re the bridge: thank you, I found it. Are you free on Thursday? I’m in bed until then.' },
  { title: 'For sale', body: 'Boat. Would exchange for a pump, or for a slightly higher boat.' },
  { title: 'Still found', body: 'Goat. Has eaten the rope, the gate, and last week’s notice about the goat.' },
  { title: 'Lecture', body: 'Dr. Thripp on The Bear, with colored slides. Dr. Thripp has asked us to stress that there will be no bear.' },
  { title: 'Chef Brimble’s', body: 'Now with a second chair! Soup of the day: Thursday’s.' },
  { title: 'Personal', body: 'Re Thursday: yes. I’ll bring grapes, and a plank.' },
  { title: 'For sale', body: 'Deck of thirty-nine. It was forty. I don’t want to talk about it. Also a playmat, slightly wept on.' },
  { title: 'Free', body: 'Piano. It’s yours if you can tell us how it got in.' },
  { title: 'Not for sale', body: 'Goat. We’ve grown used to him. The owner of Duke may visit on Sundays, and should bring a gate.' },
  { title: 'Ottoline Oddment', body: 'has one of everything, and never keeps doubles. Would whoever left the second teapot kindly come and choose between them. I can’t.' },
  { title: 'Help wanted', body: 'Lighthouse keeper. The lighthouse moves. You’ll be told more once it’s too far to swim back.' },
  { title: 'For sale', body: 'Magic mirror. Truthful. Would suit somebody better-looking.' },
  { title: 'Work wanted', body: 'Scarecrow, twenty years in one field. Leaving because of the crows. We became friends, and it wasn’t fair to the farmer.' },
  { title: 'Wanted', body: 'Tall hat, to go under a crown. The crown must end up higher than a goblin can jump. We can’t say who’s asking. It’s the king.' },
  { title: 'Services', body: 'Riddles made and mended. The sphinx is a satisfied customer. You may ask her. She may ask you.' },
  { title: 'For sale', body: 'Door. Good oak, hardly slammed. Lintel, who read this over my shoulder, would like it said that it isn’t him.' },
  { title: 'Notice', body: 'The Society for Quiet met on Friday. Somebody sneezed. There will be an election.' },
  { title: 'For rent', body: 'Room over the inn. One can hear every word. Would suit a novelist.' },
  { title: 'Thanks', body: 'To all who helped to look for the town clock. It wasn’t lost, only slow. It got in last night.' },
  { title: 'Exchange', body: 'My good dry cellar for anybody’s attic. The cellar isn’t dry. I’m told that one should lead with something.' },
  { title: 'Nana Thunderhoof', body: 'has finished the scarf. She now needs somebody to wear it who’s between here and the river. Not tall. Long.' },
  { title: 'Under new management', body: 'The haunted house on the hill. The old ghosts have kindly agreed to stay until the new ones know the stairs.' },
  { title: 'For sale', body: 'Suit of armor, large. Has started to come down to breakfast. We’d want it to go to people who talk.' },
  { title: 'Temporary', body: 'Volcano-sitter, two weeks. It mostly sleeps. Water the geraniums, not the volcano.' },
  { title: 'Notice', body: 'The Duelists’ Ring is shut on Tuesday for sweeping. Found so far: nine counters, a glove, and somebody’s nerve.' },
  { title: 'Opponent wanted', body: 'About as good as I am. The last four were better. I’d like to see what it’s like from the other side.' },
  { title: 'Equipment', body: 'Nothing that you find is too strange for me to buy. Some of it is too strange for me to keep. The Outfitter, on the square.' },
  { title: 'For sale', body: 'Eleven chairs, never sat on, by order. Callers will be expected to stand.' },
  { title: 'Free to good home', body: 'Kittens. When we said that last month, they were kittens. Please hurry. Bring a cart.' },
  { title: 'Gormagog', body: 'WILL CRUSH THIS TOWN ON SATURDAY! Or Sunday, if it’s uphill! Would somebody at the inn kindly wind the key!' },
  { title: 'Notice', body: 'Whoever borrowed the town’s long rope, please shout up, so that we know where you are.' },
  { title: 'Work wanted', body: 'Goat, experienced, seeks post at newspaper. Has read every issue, some of them twice. Apply D., the paste room.' },
  { title: 'For sale', body: 'Space for a small advertisement. This size.' },
]

export interface Letter { from: string; body: string }

/** Letters to the editor, which answer one another: one to an issue, in this order. */
export const LETTERS: Letter[] = [
  { from: 'Harbottle Crane', body: 'The new bench by the bridge faces the wall. Behind it, unseen, is the finest view of a river in nine parishes. Was nobody consulted? I wasn’t, and I’m generally consulted.' },
  { from: 'E. Thorne, carpenter', body: 'Mr. Crane asks about the bench. My order said “facing wall.” I have the paper here. I build what’s on the paper. I once built a stair to nowhere, and it’s very well used.' },
  { from: '“Contented”', body: 'Please leave the bench alone. The wall is warm until six, and it’s the only thing in town that has never asked me how I’m getting on.' },
  { from: 'Harbottle Crane', body: '“Contented” is welcome to a wall, and may have one of mine. I went back to the bench on Sunday, purely to be angry at it, and was there for forty minutes.' },
  { from: 'F. Quibble, Deputy Underclerk', body: 'The bench holds a permit to face the wall. Should it be turned, the wall will need a permit to be faced away from. Allow six years. The form is blue. We’re out of blue.' },
  { from: 'Mrs. A. Pottle', body: 'It’s my wall. Nobody had looked at it for thirty years. Since the bench came I’ve washed it and put up a geranium. I only mention this so that people know what’s at stake.' },
  { from: 'Wenna, aged seven', body: 'Why can’t there be two benches. My brother says it’s because of money. My brother is four.' },
  { from: 'E. Thorne, carpenter', body: 'I can do two benches. I can do one bench that turns. I didn’t like to say so before, as nobody has asked me anything yet except why.' },
  { from: 'Harbottle Crane', body: 'The turning bench was tried on Saturday, with four of us aboard. I’d like to thank the healer, and also the gentleman downstream with the net.' },
  { from: 'The gentleman downstream', body: 'Not at all. I may add that from the water, where Mr. Crane and I had time to look, the best view is of the wall. The geranium is doing nicely.' },
  { from: '“Contented”', body: 'The bench has faced the river for a week now. It’s very beautiful and it won’t keep still. Could anybody tell me how the geranium is?' },
  { from: 'Mrs. A. Pottle', body: 'In flower, thank you, and nobody to show it to. I’ve taken to carrying a kitchen chair out there of an evening. There’s room beside it for another chair.' },
  { from: 'Harbottle Crane', body: 'I move that the bench be turned back, and that a river be painted on the wall for those who want one. I’ll pay for the blue. Mr. Quibble needn’t know that there is any.' },
  { from: 'Wenna, aged eight', body: 'I did the ducks.' },
  { from: '“Upstream”', body: 'I’ve now seen the wall. It’s handsome, the ducks are first-rate, and I stayed until dark between two very pleasant people on kitchen chairs. But the river is running the wrong way. Was nobody consulted?' },
]

export const CORRECTIONS: string[] = [
  'Last week we called the mayor “a large, slow boat.” This was the caption for the boat. The boat has been very decent about it.',
  'We reported that the dragon had been slain. This should have read “plain.” The dragon has been to our office about both words.',
  'We said that {player} is nine feet tall. We had measured the shadow, at about five o’clock.',
  'We said that first prize for pies had gone to Mrs. Pottle’s rhubarb. It went to Mrs. Pottle. The rhubarb has been told.',
  'The Daily Mulligan does not come out daily. We’re sorry if anything gave that impression.',
  'The recipe for plum cake left out the plums. Eleven readers have written to say that it’s the best plum cake they ever made. We don’t know what to do about this.',
  'The item “Wizard Vanishes” belonged under Theater and not under Deaths. He would like his house back.',
  'On Tuesday’s front page the word “not” was left out. We apologize to both families and to the horse.',
  'It isn’t true that {player} defeated the moon. It was setting anyway.',
  'Our map showed the river running through the inn. The innkeeper asks that people stop bringing rods, and that whoever caught something come and explain.',
  'Our obituary of old Mr. Hobb was premature. He has read it, and asks if we’d run the paragraph about his singing again.',
  'We printed that the town meeting was at seven. It was at six. Those who came at seven held a meeting too, and have passed a law.',
  'In Friday’s picture, the bear was named as Councilman Fenn, and Councilman Fenn as the bear. Each has asked for a copy.',
  'Last week’s correction was correct. So was what it corrected. We’d like to withdraw the week.',
  'The goat pictured was not Duke. Duke is darker about the ears, and brought the picture back to us himself, in part.',
  'We said that {town} has four hundred souls. It has four hundred people. The souls haven’t been counted, and one baker is thought to have two.',
  'There were no mistakes in last week’s paper. Owing to a mistake, it wasn’t printed.',
  'We described the new bench as “controversial.” It’s oak.',
  'The horoscope for Blue and the instructions for the pump changed places on Monday. Several readers say it was their best week in years. The pump has met somebody.',
  'The letter signed “The Baker’s Wife” was from the baker. The letter signed “The Baker” was from the goat.',
]

export interface Puzzle { headline: string; body: string }

/** The chess corner. It's the same problem every week, "White to play and mate in two," and these are what came in about it, in order. */
export const CHESS: Puzzle[] = [
  { headline: 'White to Play and Mate in Two', body: 'As first printed in Alpha, and in every issue since. No correct answer has been received. Our thanks to all who tried, and to the one who sent soup.' },
  { headline: 'Queen Takes Everything?', body: 'This is proposed by a reader, whose spirit we admire. We set it up and tried it. She takes a great deal, but the king gets out by the stairs.' },
  { headline: 'Bishop or Thumbprint?', body: 'Many ask about the piece on the far left. We’ve been back to the Alpha printing, and it’s there too. Please assume that it moves diagonally.' },
  { headline: 'Grand Master Says “Ah”', body: 'He studied the problem for nine hours at our office, said “Ah,” and went home. We wrote to ask what he meant. His wife says that he’s still saying it.' },
  { headline: 'A Word from Black', body: 'Three readers who only ever play Black ask what they’ve done to be mated in two every week for years. We put this to White. White is thinking.' },
  { headline: 'Composer Found', body: 'The man who made the problem is alive and well, and keeps geese. He remembers it fondly. He asked us whether anybody ever got it, as he never did.' },
  { headline: 'Sealed Answer Opened', body: 'The solution has been in our safe since Alpha. It was opened on Friday at a small ceremony, with sherry. It says: “See next week.”' },
  { headline: 'Solved! But No', body: 'Miss Orla Finch, aged nine, sent a mate in two that’s sound in every line. It’s the answer to a different problem. She has kindly offered to send us the problem.' },
  { headline: 'We Count the Pawns', body: 'White has nine. This explains a good deal. We asked our readers which to take off, and not one would hear of it. He’s been there so long.' },
  { headline: 'The Well Is Asked', body: 'We lowered the board on a rope. After a while the well said, “Timetwister.” We’ve picked up all the pieces and begun again, and it does feel different.' },
]

/** For each color, and for those of none (Colorless), one to read when things go well and one for when they don't. */
export interface Horoscope { color: 0 | 1 | 2 | 3 | 4 | 8; mood: 'up' | 'down'; text: string }

export const HOROSCOPES: Horoscope[] = [
  { color: 0, mood: 'up', text: 'You’ll be asked to judge a cake. The stars can’t be seen to interfere, but it’s the second from the left.' },
  { color: 0, mood: 'down', text: 'Your plans will be upset by a duck. The duck isn’t against you. The duck has plans too.' },
  { color: 1, mood: 'up', text: 'You’ll know exactly what somebody is about to say, and you’ll let them say it. They’ll tell people about you.' },
  { color: 1, mood: 'down', text: 'You’ve thought of everything but Thursday. Bring a towel.' },
  { color: 2, mood: 'up', text: 'An old debt will be repaid by somebody who had hoped that you were dead. Act surprised. They will.' },
  { color: 2, mood: 'down', text: 'Somebody will bring you soup and refuse to say why. It isn’t poisoned. That’s what will bother you.' },
  { color: 3, mood: 'up', text: 'You’ll go to break something and mend it by accident. Tell no one, or they’ll all bring you their clocks.' },
  { color: 3, mood: 'down', text: 'The stars ask for a little warning the next time you throw something. One of them is still out looking for it.' },
  { color: 4, mood: 'up', text: 'Something that you planted and forgot has come up. It’s taller than you are, and it knows your name.' },
  { color: 4, mood: 'down', text: 'You’ll be passed on a hill by a courier, a cloud, and somebody’s aunt. The aunt will wait at the top with half a sandwich.' },
  { color: 8, mood: 'up', text: 'Everything goes with you today, including a dog you’ve never met.' },
  { color: 8, mood: 'down', text: 'The stars have no record of you. It’s a clerical matter, and nobody’s fault. Do as you like until Friday.' },
]
