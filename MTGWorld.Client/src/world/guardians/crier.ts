import { type Area, type Site } from '../area.ts'
import { SET_NAMES } from '../mobs.ts'
import { posted } from '../people.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { type Look, turnTo } from '../sim/types.ts'
import { cried, type Wishing } from '../systems/wish.ts'
import { spotsNear } from '../town.ts'
import { holders, postOf } from './index.ts'

// The news of the latest set: someone who cries it in every town, and a poster by the card shop.

/** What there is to say of each set as it comes out, in the order of SET_NAMES. */
export const NEWS: readonly (readonly [string, string])[] = [
  ['Cards! Small ones, with pictures! It\u2019s going to be the next big thing!', 'The first set of cards is called Alpha. They say more sets will follow!'],
  ['Fresh off the camel! Genies, mostly polite, and sand in every pack!', 'If you find a lamp, rub it. If you find a djinn, apologize.'],
  ['Dug up this morning! Some of it is still running! Please count your fingers!', 'It\u2019s all cogs and brothers who don\u2019t get on. Best not to ask which one started it.'],
  ['Legends, every one! Bring a chair, their names are very long!', 'Some of them come in several colors. My wife says that\u2019s showing off.'],
  ['It\u2019s dark! That\u2019s the whole of the news! Mind the step!', 'Bring a candle. Bring two. Something in there eats candles.'],
  ['Empires, falling! Get them while they\u2019re still up!', 'Mushrooms and thrulls, all of them small, and never fewer than you had yesterday.'],
  ['Put on a scarf! It\u2019s ice, all the way down, and the ice has opinions!', 'Snow on the lands, snow in the packs. I\u2019ve stopped feeling my bell hand.'],
  ['There\u2019s no place like it! Which is just as well!', 'A baron with a very large family, and none of them come out by day. Lovely people, I\u2019m told.'],
  ['Everybody has made friends! It can\u2019t last! Buy now!', 'You may pay for it with other cards! No, not with turnips. I asked.'],
  ['From the jungle! Everything in it has teeth or a proverb!', 'If the shade under that tree looks at you, walk on.'],
  ['I saw this one coming!', 'They come out of nowhere this time and hit you before they\u2019ve said hello.'],
  ['A ship that flies! They\u2019ve hired everybody, even the squee!', 'It\u2019s light, it\u2019s weather, and there\u2019s a captain in it. That\u2019s all I can tell you.'],
  ['Storm\u2019s up! Hold on to your hats, your shadows and your slivers!', 'You can buy your spells back now! I wish it worked with trousers.'],
  ['A great dark fortress, now with walls! Walls that hit back!', 'They all have spikes in this one. Hug nobody.'],
  ['Everybody out! In an orderly fashion! That\u2019s an exodus!', 'If you\u2019re behind, this one helps you catch up. I\u2019ve bought forty.'],
  ['A saga! In parts! With a lunch between them!', 'Don\u2019t blink. Some have won before they sat down. I say it should be looked into.'],
  ['He\u2019s left us a legacy! It hums, and nobody will sign for it!', 'Half of it repairs itself. The other half is under the table laughing.'],
  ['It was destiny! It says so on the wrapper!', 'It ends well for somebody. I haven\u2019t read the last page.'],
  ['Put on your mask! No, the other one. Now you look like a merchant!', 'You needn\u2019t pay for half of them. My cousin the shopkeeper is in tears.'],
  ['Somebody\u2019s nemesis! Look behind you! Not that one!', 'Everything in it fades. So buy it quickly.'],
  ['It was foretold! And here it is, on a Tuesday, as foretold!', 'Everybody has to pay for everything, even for the prophecy. I saw that coming too.'],
  ['We\u2019re being invaded! In every color! Do bring the children!', 'Two spells on one card! They\u2019ll be putting two sides on them next.'],
  ['The planes have shifted! Check that your house is still yours!', 'There are pet dragons about. They choose the person, and they choose wrongly.'],
  ['It\u2019s the apocalypse! One day only, or possibly for good!', 'Even the colors that hate each other are getting along. That\u2019s how you can tell.'],
  ['An odyssey! Pack sandwiches!', 'Don\u2019t throw anything away. This time the rubbish heap plays cards as well.'],
  ['It\u2019s torment! We\u2019ve sold out twice!', 'Mostly black this one. My mother says it\u2019s a phase.'],
  ['You will all be judged! Kindly, we hope!', 'They want you to have a wish. Be careful what you wish for. I got this bell.'],
  ['An onslaught! Of cards! Form a line!', 'Some of them come face down. If you\u2019ve bought a surprise, no refunds.'],
  ['Legions! Nothing but creatures! Nowhere to sit!', 'It\u2019s all feet. The street hasn\u2019t been this full since the goat won.'],
  ['The scourge! It\u2019s dragons again! It\u2019s always dragons in the end!', 'That\u2019s the last one, they say. They\u2019ve said that before.'],
  ['Take a good look at yourself! Oh. I\u2019m told it\u2019s Mirrodin, not mirrors!', 'It\u2019s metal from the grass up. The more of it you own, the cheaper it gets. I\u2019ve told my landlord.'],
  ['It\u2019s dark, it\u2019s steel, and it can\u2019t be destroyed! I\u2019ve dropped my bell on it twice!', 'When one of them falls apart, another puts on the pieces. We do that at home, with coats.'],
  ['The fifth dawn! I\u2019ve been up since the first!', 'It likes to be paid in every color at once. I gave the baker all five, and he still wanted money.'],
  ['Champions! All the way from Kamigawa! Kindly take your boots off before you open a pack!', 'Everything in it has a spirit: the rocks, the rivers, the lanterns. I’ve said sorry to my bell.'],
  ['I’ve been betrayed! By my own brother! For a pack of these! I’d have done the same!', 'It’s full of ninjas! You can’t see any? Well, there you are!'],
  ['We’re saved! Nobody’s told me from what! I’d stay indoors, to be safe!', 'It’s wise to hold seven cards, they say. I’ve got nine, and I’m ringing this with my elbow.'],
  ['It’s all one city! I’ve been crying this since dawn, and I’m still on the same street!', 'There are ten guilds, and four of them are in. The other six are out to lunch.'],
  ['It’s a pact! Three more guilds have signed! I was only asked to hold the pen!', 'Some of them haunt you once they’re dead. It says so on the card. I’ve looked under my bed.'],
  ['There’s dissension! No, there isn’t! Yes, there is! You see how it starts!', 'The last three guilds are in, so that’s all ten. They’ve agreed on the price, and nothing else.'],
  ['It’s a cold snap! That was my bell you heard! It’s in two pieces!', 'It goes with Ice Age, and it’s only just got here. It says that the roads were bad.'],
  ['Or it was out! Or it will be! Has anybody got the time?', 'It’s full of cards from years ago. So is my attic, and nobody ever rang a bell for that.'],
  ['It’s chaos! Black is white, green is blue, and I’m the baker!', 'There’s another world, they say, where the town does the shouting and I get to listen.'],
  ['Cards from the future! I asked them how I’m getting on! They changed the subject!', 'Some are from sets that don’t exist yet. If my bell rings twice, one of them is tomorrow’s.'],
  ['It has lore, and you might win! Lorwyn! I wrote that myself, and it took all week!', 'The sun never sets in it, and nobody’s human. The nearest thing to me is a boggart.'],
  ['Good Morningtide to you all! It’s ten at night? Well, nobody tells me anything!', 'Everyone in it has a trade now: rogue, soldier, wizard. No criers. I’ve written to them.'],
  ['You asked for shadow! You asked for moor! Now you’re all asking for a lamp!', 'Pay in this color or that one, it isn’t fussy! Nor are the scarecrows. One has my coat on.'],
  ['It’s Eventide! I’ve had a look, and it isn’t even! It’s much higher on the left!', 'You can cast some of them again if you throw away a field. The farmer would like a word.'],
  ['Alara! Alara! No, nothing’s on fire! That’s its name! Do mind the shards!', 'It was one world once, and now it’s in five pieces. It was like that when I got here.'],
  ['Everything’s running together! It’s the ink, mostly! I left my notes out in the rain!', 'Five worlds have run into each other, and every one of them says it had the right of way.'],
  ['It’s a world! A bouncing baby world! Mother and shards are doing well!', 'Every single card in it is gold! I bit one, to be sure. It’s cardboard.'],
  ['It’s got next year’s date on it already! I wish they’d do that with the fish!', 'Half of it’s old friends, and half you’ve never met. It’s a wedding, and it’s yearly now.'],
  ['Landfall! Mind your heads! It isn’t the leaves this year, it’s the hills!', 'There’s treasure in some of the packs, they say! I got a map. It leads to another pack.'],
  ['Shh! Not so loud! It’s… oh. It’s awake. That was me, wasn’t it?', 'The lands in it get up and go for a walk! If you meet my garden, tell it that supper’s ready.'],
  ['All rise! No, sit down, sit down! It’s them that are rising!', 'One of them costs fifteen, and eats everything you own! I’ve a boy of fifteen just like it.'],
  ['Five Titans! You can’t see any? Well, that’s a foot you’re leaning on!', 'It lets you scry! That’s like what I do, only quieter, and you find something out.'],
  ['Mirrodin’s back, and it’s got scars! It says we should see the other plane!', 'Some of it’s poisonous, but you’re only dead at ten. I’m at nine, and I feel grand.'],
  ['Mirrodin’s besieged! Nobody gets in or out! These packs came over the wall by catapult!', 'They ask whose side I’m on, the Mirrans’ or the Phyrexians’. I said the sunny side.'],
  ['It’s New Phyrexia! It’s the same old Mirrodin, only they’ve had the decorators in!', 'If you’re short of mana, you may pay with your life. I told them that the bell’s had mine.'],
  ['It’s got bloodthirst! I offered it tea! I offered it lemonade! It only looks at my neck!', 'Some of the monsters in it aren’t real, and they’re gone if you point! Oh, now you’ve pointed.'],
  ['Everybody in! It’s Innistrad! Nobody stays out after dark in it, or not for long!', 'The cards have two sides now! I said they would, years ago, and everybody laughed!'],
  ['It’s a dark ascension! I’ve had those! It’s when the candle goes out on the stairs!', 'Whatever dies in it comes back one size larger. My sweaters only ever go the other way.'],
  ['Avacyn’s been restored! I had a chair restored once! It came back with no wings at all!', 'It’s a miracle if it’s the first card you draw. If it’s the second, it’s only expensive.'],
  ['Thirteen! I’m not superstitious! I rang twelve times, and then I coughed!', 'In this one you go out alone, and everybody cheers from home. It’s just how I got this job.'],
  ['You can’t return it! I tried, with the receipt and all! They only do exchanges!', 'Five of the guilds are back. I asked after the other five, and now I’m being detained.'],
  ['I wasn’t invited either! Act as if you know the host, and make for the food!', 'The other five guilds are in, and they’ve brought friends. The ghosts are by the coats.'],
  ['I’ve passed you three times now! Don’t anybody move! You’re my landmark!', 'All ten guilds are racing in it, and a dragon made the rules. He’s told them nearly all of them.'],
  ['I’ve counted the cards, and there are only 249! Somebody’s had the rest!', 'The slivers are back, with arms and legs! I let one ring my bell, and now they all can.'],
  ['Theros! Oh, it’s not “the rose”? I’ve brought flowers, and now I feel a fool!', 'The gods in it only turn up if you’re devoted enough. I’ve been ringing since breakfast.'],
  ['Born of the gods! I was born over the bakery! But the rolls were divine!', 'The monsters ask for tribute, or you’ll be sorry. I paid, and now it’s a bigger monster.'],
  ['We’re off into Nyx! My mother said nix, so I’ve climbed out of the window!', 'It’s got constellation in it. I came last in the sack race, and they gave me one of those.'],
  ['Your creatures can chip in for your spells! I asked my geese to do that, and I got an egg!', 'Some of the cards were thought up by outsiders. I’m outside all day, and nobody asked me.'],
  ['Khans! Five of them! It khan’t all be the same tent, so please make room!', 'All the dragons are dead in this one, they say. I shouted “dragons,” and nobody ducked.'],
  ['Somebody’s forged fate! Twice! I know the signature, and that isn’t how she does her F!', 'It’s all from a thousand years ago and more. It’s the oldest news I’ve ever been late with.'],
  ['Does this drag on? It does! It’s dragons, from the first card to the last!', 'Somebody’s changed the past, and there never were any khans. So what was I shouting about?'],
  ['Five heroes, back when they were small! I was small once! Nobody made a card of it!', 'Turn them over, and they’ve grown up. I tried it with my nephew, and he only got dizzy.'],
  ['There’s a battle for Zendikar! I put in a bid! I’d thought that it was an auction!', 'Some of the cards are red, and say they’ve no color at all. My nose tries that every winter.'],
  ['It’s an oath! I swore one this morning, when I dropped my bell! Mine isn’t on a card!', 'Four heroes have sworn to watch the gate. I’ve been around the back, and there’s no fence.'],
  ['There are shadows over Innistrad! It’s evening! I wouldn’t read too much into it!', 'It’s full of clues, at two mana each! People say that I haven’t one. Now I know why.'],
  ['It’s an eldritch moon! I don’t know what eldritch means, but it’s got feelers, and it waved!', 'In this one, big things climb out of smaller things. I’ve looked in both my boots since lunch.'],
  ['It’s an inventors’ fair! Here’s mine! It’s a bell that rings itself! Nobody needs to… oh.', 'There are vehicles in it, and they won’t stir without a crew. I’ve a wheelbarrow just like that.'],
  ['Aether you revolt, or you don’t! Make up your minds! I’ve only got the pitchfork until four!', 'It’s a whole city, out in the street and shouting! I get paid for that! They’ll ruin me!'],
  ['Amonkhet! And that’s a wrap! No, come back, I’ve not finished! It’s the mummies I mean!', 'There are five trials in it, with prizes. I had a trial once, over a ladder. No prize.'],
  ['It’s the Hour of Devastation! I asked them which hour, so that I could be out!', 'The new gods are a beetle, a locust and a scorpion. I’ve said a prayer to my doormat.'],
  ['There’s an X in it! Everybody knows what that means! Stand back, I’ve brought a shovel!', 'It’s full of dinosaurs, and some like it when you hit them! I heard that from a pirate.'],
  ['Rivals! I’ve got one myself! He cries in the next town, and his bell’s bigger!', 'Own ten things, and a golden city gives you its blessing! I make it six, counting each boot.'],
  ['Dominoes! Oh, Dominaria? I’ve stood them all up in a row now, so nobody sneeze!', 'Anything famous in it is historic, and so is any old machine. My knees have put in for it.'],
  ['There’s been no core for three years! I don’t know what’s been holding it all together!', 'It’s about five old dragons, and one of them wrote it. He comes out of it very well.'],
  ['Guilds of Ravnica! I thought it said “gilds”! Does anybody need a bucket of gold paint?', 'The strong ones mentor the weak ones! I asked for a mentor, too. He’s eight, and strict.'],
  ['I’ve pledged allegiance to all five guilds, to be polite! They’ve compared notes!', 'It’s got spectacle in it, they say. I had a pair of those, until I sat on them.'],
  ['There’s a war on, and it’s over a spark! Has nobody told them? I’ve a whole box of matches!', 'There’s a planeswalker in every pack! Mine won’t come out. She says it’s raining.'],
  ['There it is, on the horizon! I’ve walked at it for an hour, and it keeps backing away!', 'It goes straight through to Modern, and doesn’t stop at Standard. I was waiting at Standard.'],
  ['I can see it perfectly! Both twenties! It’s the rest of you that’s a blur!', 'It has three Chandras in it, each hotter than the last. The town has one bucket.'],
  ['It’s Throne of Eldraine! They won’t say who’s thrown it, or whose window it went through!', 'The gingerbread in it gets up and runs! I bought a bun, to be safe, and now I can’t find it.'],
  ['I asked the way to Theros! It’s beyond death, they say, and then left at the pump!', 'The dead in it escape from the graveyard! I’ve been told to count ours, twice a night.'],
  ['Behemoths! A whole lair of them! If that’s the size of the moths, take in your woolens!', 'Put one beast on another, and it’s all one beast! I tried it with the goat. I’m underneath.'],
  ['Twenty-one! It may stay out as late as it likes! I’m still to be home by nine!', 'It’s full of good dogs! I whistled for one, and eleven came. It’s my best crowd yet.'],
  ['Zendikar Rising! I’ve had mine by the stove, under a cloth, and it’s twice the size already!', 'A full party’s a cleric, a rogue, a warrior and a wizard! At mine, the rogue left with the cake.'],
  ['Kaldheim! I’ve called ’im twice, and he still hasn’t come! I’ll have to do it by myself!', 'Pay two now and the rest later, face down, and nobody may look! That’s how I bought my house.'],
  ['Strixhaven? No, strix haven’t! I asked one, up in the barn, and all it said was “who”!', 'It’s a school for mages! I rang my bell outside, and four hundred of them ran out to play!'],
  ['There’s a second horizon! It was behind the first! So that’s what it was backing into!', 'It’s full of squirrels! They’ve asked what I’d take for my bell! They’re offering nuts!'],
  ['The Forgotten Realms! I had them here a minute ago! Look under your chairs, would you?', 'It has a die with twenty sides! Mine’s rolled into the pond! The frog says it’s a four!'],
  ['There’s a midnight hunt! It’s for my other slipper! You’re all up now, so do look!', 'If nobody casts a spell, it gets dark! So don’t all look at me! I’ve only got a bell!'],
  ['Do you take these cards? I do! Then you may now kiss the… no! Mind her teeth!', 'Everybody’s to bring the bride a card! I’ve brought her fifteen, and I left the wrapper on!'],
  ['Neon Dynasty! I’ve put my knee on one, as it says, and it hasn’t lit up at all!', 'It’s Kamigawa again, 1,200 years on! Nobody ever said we could put our boots back on!'],
  ['It says a new cap, and a… what? My notice is torn! I’ve got the cap on, and a herring!', 'Five families of crooks run the town in it! I saw nothing! I’m to shout that every hour!'],
  ['All of Dominaria, united! And here we can’t even agree on what to call the cat!', 'Anybody in it may be a sleeper agent! I watched my uncle all Sunday. He’s only a sleeper.'],
  ['It’s the Brothers’ War! Never mind who had it first! Share, or it goes in the cupboard!', 'Have them small now, or wait and have them big! My mother couldn’t wait, and here I am.'],
  ['All will be one! It’s a quarter to, so there isn’t long! Has everybody had their lunch?', 'There’s oil on everything in it! I did the garden gate. It doesn’t squeak now. It preaches.'],
  ['It’s the March of the Machine! It was due in March, but the machine had it down for April!', 'I always said there was a battle in the cards! There are 36, and they’re in sideways!'],
  ['There’s one ring in it, and everybody’s after it! I’ve done forty today, and nobody’s come!', 'It’s Middle-earth! I dug up the garden, to have a look at ours, and it’s mostly potatoes!'],
  ['We’re back in Eldraine, and it’s gone wild! I only turned my back for four years!', 'Half of it’s under a sleeping curse, and they want me to ring louder! At last!'],
  ['I’d sworn off packs for good! Then they showed me these caverns, and I caved in!', 'I cried the news down a hole, and it cried it back, word for word! It’s after my job!'],
  ['Murders, up at the manor! I make it three! They’re up on the roof, and they all say caw!', 'It’s full of cases, all to be solved! I’ve opened mine, and it was the trombone!'],
  ['Outlaws, at Thunder Junction! I’ve only got in-laws! Would anybody care to swap?', 'In this one it’s a crime just to point at a neighbor’s things! I’ve turned myself in twice!'],
  ['A third horizon! That’s one in front, one behind, and one on the left! I’m fenced in!', 'It’s got energy in it! I had some of that myself, at six this morning! Has anyone seen it?'],
  ['I only want to Bloomburrow it! I’ll bring it back! The pitchfork was different!', 'There isn’t one person in it! It’s all mice and rabbits! The cat says it’s the best set yet!'],
  ['It’s Duskmourn! Well, is it dusk, or is it morn? I’ve got my nightshirt on over my trousers!', 'The whole world’s one haunted house in it! You pay to get each door open, and then you’re sorry!'],
  ['Foundations! I was told to lay them! I’ve put forty packs in the mud, and still no house!', 'It’s good for beginners, they say! I’ve read it all, and you hold a bell by the other end!'],
  ['Aetherdrift! Do you all catch my drift? Well, somebody had better! It’s rolling toward the pond!', 'It’s a race across three worlds! They say I came in ninth! I’d only gone out for bread!'],
  ['It’s a dragon storm! We’re to expect scattered scales, and some bright spells! Mind that spell!', 'The khans are back! I said there were khans, and I said there weren’t! So I was right twice!'],
  ['This is your final fantasy! Do choose well! I had mine, and it was a job indoors!', 'You buy a staff in it, and a hero comes along to hold it! Mine wants to know who’s cooking!'],
  ['It’s the Edge of Eternities! Do stand back! A man dropped his pie off it, and it’s still going!', 'It’s all out in space, where nobody can hear a bell! My wife has asked how soon I can start!'],
  ['It’s Spider-Man! I’ve brought a glass and a bit of card, and he won’t go under the glass!', 'Half of them have a secret identity! Mine’s that I’m shy! Now I’ve told the whole square!'],
  ['It’s full of bending! Water, earth, fire and air! I bent down for a penny! I’m still down here!', 'He’s the last airbender, they say. I’m the last with the news. I’d overslept.'],
  ['It’s Lorwyn, eclipsed! I can’t see it at all! You there in front, would you sit down?', 'It’s day in one half of it and night in the other! I’ve shut one eye, to be fair to both!'],
  ['Teenagers! I told them to be home by ten, and they say they always are! They’re turtles!', 'There’s an anchovy and banana pizza in it! It destroys a creature! I’ve had two slices!'],
  ['Secrets of Strixhaven! I’m to keep them to myself! Nobody’s thought this job through!', 'Everybody in it comes prepared! I’ve come out with a ladle! It’s very hard to ring a ladle!'],
  ['It’s a marvel! I say that about every set, but this time it’s printed on the wrapper!', 'Every villain in it has a Plan! I’ve got one myself! It’s soup, and then straight to bed!'],
  ['I know, I’m shouting again! It’s a bad hobbit! I gave it up on Monday, and it was awful!', 'It’s got riddles in it! What’s loud, and has a bell, and nobody listens to it? No hurry!'],
  ['Reality’s got a fracture! It’s in a cast, and we may all sign it! Mind the wet bit!', 'There’s a crier on a card at last! I did write! It’s most use once it’s dead, they say!'],
]

const NAMES = { m: ['Barnaby', 'Osbert', 'Hob', 'Cuthbert', 'Jolyon', 'Bartram', 'Fabian', 'Rufus'], f: ['Tilda', 'Wilhelmina', 'Prudence', 'Dorcas'] }
/** Who cries the news in a town. */
export function crierOf({ id }: { id: number }): { name: string; variant: number; look: string } { const { first, variant } = posted(id, 3, NAMES); return { name: `${first} the Crier`, variant, look: `crier/${variant}` } }
/** Seconds between two rounds of the bell, for whoever is near. */
const RINGS = 7

/** What a crier has to say just now: the news twice over, and what would bring the next. */
function tidings(sim: Sim): string[] {
  const n = Math.min(sim.released, NEWS.length - 1), more = n + 1 < NEWS.length, p = sim.trail[0]?.by ?? sim.player
  const lines = [n ? `Hear ye! ${SET_NAMES[n]} is out! ${NEWS[n][0]}` : `Hear ye! ${NEWS[0][0]}`, NEWS[n][1], ...cried(sim.systems.find(s => s.name === 'wish') as Wishing | undefined, sim.day + (sim.town?.id ?? 0))]
  const next = [...holders(sim.world)].filter(([, g]) => !sim.beaten.has(postOf(g))).sort(([a], [b]) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[0]
  if (more) {
    lines.push(sim.season.near >= 0.6 ? `${SET_NAMES[n + 1]} is nearly here! A little more excitement about cards, and it comes out!` : `The next set is ${SET_NAMES[n + 1]}! Beat new creatures out of ${SET_NAMES[n]}, collect its cards and win its drafts, and it comes out sooner!`)
    if (next) lines.push(`Nothing brings ${SET_NAMES[n + 1]} nearer than beating a guardian! ${next[1].name} is still waiting at ${next[0].name.replace(/^The /, 'the ')}!`)
  }
  return lines
}

/** Puts a crier into a town the player has come into, and a poster by its card shop. */
export function criers(sim: Sim, area: Area) {
  if (area.kind !== 'town') return
  const old = sim.actors.find(a => a.look.startsWith('crier/'))
  if (old) { old.lines = tidings(sim); return }
  const town = sim.trail.at(-1)!.by, spot = spotsNear(area, area.start.x - 2, area.start.y - 4, 5, x => Math.abs(x - area.start.x) > 1.4)[0] ?? [area.start.x, area.start.y - 4]
  const who = crierOf(town)
  let ring = 1.5
  sim.actors.push(Object.assign(actor(sim, who.look as Look, area.region[0], who.name, null, spot[0], spot[1]), {
    variant: who.variant, lines: tidings(sim), facing: Math.PI / 2,
    /** Stands and rings, but not over anyone's talk. */
    mind(sim: Sim, me: { x: number; y: number; facing: number; waits: number }, dt: number) {
      const p = sim.player, d = Math.hypot(p.x - me.x, p.y - me.y)
      me.waits -= dt
      me.facing += turnTo(me.facing, d < 5 ? Math.atan2(p.y - me.y, p.x - me.x) : Math.PI / 2) * (1 - Math.exp(-6 * dt))
      if ((ring -= dt) > 0 || d > 11 || sim.speech) return
      ring = RINGS
      sim.happenAt('oyez', { x: me.x, y: me.y, region: area.region[0] })
    },
  }))
  const shop = area.sites.find(s => s.kind === 'door' && s.id === 0)
  if (shop) area.sites.push(poster(sim, shop))
}

/** The poster in the card shop's window: it tells of whichever set is the latest as one reads it. */
const poster = (sim: Sim, shop: Site): Site => ({
  id: 98, kind: 'thing', name: 'Poster', region: shop.region, x: shop.x - 1.05, y: shop.y + 0.25, ex: shop.x - 1.05, ey: shop.y + 0.9, v: 0, tall: 2.1,
  get lines() { const n = Math.min(sim.released, NEWS.length - 1); return [`\u201cNOW IN THE SHOPS: ${SET_NAMES[n].toUpperCase()}.\u201d`, 'Somebody has drawn a mustache on the dragon on the poster.', '\u201cYes, we have packs. No, you may not sniff them first.\u201d'] },
})
