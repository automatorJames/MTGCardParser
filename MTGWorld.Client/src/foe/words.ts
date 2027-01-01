// What those across the table say, which is little: a line as they sit down, now and then one in between, and one at the end. Each
// has a temper that says what sort of thing comes out of them, and the famous ones have a few words of their own.

export type Temper = 'beast' | 'noble' | 'grand' | 'sly' | 'silly' | 'gruff' | 'gentle' | 'grave' | 'machine' | 'wild'
/** As the duel begins; struck hard; nearly beaten; having struck hard; having won; having lost. */
export type Moment = 'begin' | 'hurt' | 'low' | 'gloat' | 'win' | 'lose'
export const MOMENTS: Moment[] = ['begin', 'hurt', 'low', 'gloat', 'win', 'lose']
/** No line is longer, or it couldn't be read in passing. */
export const LONGEST = 40

type Said = Record<Moment, string[]>
export const WORDS: Record<Temper, Said> = {
  beast: {
    begin: ['Grrr?', '*sniffs the deck*', '*sits*', 'Rrr.'],
    hurt: ['Yowp!', 'Rrrgh!', '*growls*'],
    low: ['*whimpers*', '*ears go flat*', 'Mrr\u2026'],
    gloat: ['*tail wags*', 'Rowr!', '*licks chops*'],
    win: ['*victory lap*', '*sits on your card*'],
    lose: ['*slinks off*', 'Awoo\u2026', '*leaves a paw print*'],
  },
  noble: {
    begin: ['Honor to us both.', 'May the better deck win.', 'After you.'],
    hurt: ['A fair blow!', 'Well struck!', 'Oof. Good form.'],
    low: ['I do not yield!', 'It\u2019s only a scratch. All over.'],
    gloat: ['Have at you!', 'Shall I go easier?'],
    win: ['You fought bravely.', 'A worthy match!'],
    lose: ['Well played. Truly.', 'I yield, and I bow.', 'Honor to you.'],
  },
  grand: {
    begin: ['You may shuffle.', 'Ah. A snack that plays cards.', 'I have ages. You have a few turns.'],
    hurt: ['You DARE?', 'That one was a relic!', 'Impudent.'],
    low: ['This is beneath me!', 'I was distracted.', 'Impossible!'],
    gloat: ['Kneel. Or sit. You\u2019re sitting.', 'Bask.', 'Yes. Tremble.'],
    win: ['As was written.', 'Run along, morsel.', 'Naturally.'],
    lose: ['We shall not speak of this.', 'I let you win.', 'Hmph. HMPH.'],
  },
  sly: {
    begin: ['Do take your time.', 'Is that your deck? Oh, dear.', 'Cut? With pleasure.'],
    hurt: ['Rude.', 'Tsk.', 'I\u2019ll remember that.'],
    low: ['Just as I planned. Nearly.', 'Hm. Hmm.', 'Look! Behind you!'],
    gloat: ['Did that sting?', 'Oops.', 'So sorry. I\u2019m not.'],
    win: ['Pleasure doing business.', 'You blinked.'],
    lose: ['You cheated. I\u2019m impressed.', 'I was never here.', 'Well, well.'],
  },
  silly: {
    begin: ['Which end is up?', 'I brought snacks!', 'I know ALL the rules. Two.', 'Me first! No, you! No, me!'],
    hurt: ['Ow! Hey! Ow!', 'That was my good side!', 'Not the ear!'],
    low: ['Uh-oh.', 'Can we start over?', 'Is this winning?'],
    gloat: ['Hee hee hee!', 'BONK!', 'Did you see that? DID YOU?'],
    win: ['I won? I WON!', 'Again! Again!', 'Tell my mom!'],
    lose: ['Best game ever!', 'I ate the rules anyway.', 'Wait. Did I win?'],
  },
  gruff: {
    begin: ['Sit. Play.', 'Hmf.', 'No talking.', 'You\u2019re small.'],
    hurt: ['Hrgh!', 'That all?', 'Felt that.'],
    low: ['Still standing.', 'Hrm. Not good.'],
    gloat: ['SMASH.', 'Hah!', 'Got more.'],
    win: ['Hmf. Good arm, though.', 'Done. Lunch.'],
    lose: ['Hmf. Fair.', 'You hit good.', 'Don\u2019t tell the others.'],
  },
  gentle: {
    begin: ['Oh, how lovely. Company.', 'Are you sitting comfortably?', 'Good luck, dear.'],
    hurt: ['Goodness!', 'Oh my.', 'My, you\u2019re strong.'],
    low: ['Oh dear, oh dear.', 'You\u2019re doing so well.'],
    gloat: ['Sorry!', 'Oh! Was that me?', 'I do hope that didn\u2019t hurt.'],
    win: ['You were wonderful.', 'Have a biscuit. Take two.'],
    lose: ['Well done, you!', 'That was fun. Eat something.', 'I\u2019m proud of you.'],
  },
  grave: {
    begin: ['\u2026', 'Life is short. Yours, I mean.', 'You smell alive.', 'Eternity. Then cards.'],
    hurt: ['That\u2019ll never heal.', 'My rib. Pass it here?', 'Hssss.'],
    low: ['Oh no. Not again.', 'I\u2019ve died better.'],
    gloat: ['Join us.', 'Cold, isn\u2019t it?', 'Hhhhheh.'],
    win: ['Everyone loses in the end.', 'Rest. In pieces.'],
    lose: ['Back to bed, then.', 'I\u2019ve had worse deaths.', 'Finally, some peace.'],
  },
  machine: {
    begin: ['*click*', 'OPPONENT: SMALL.', '*winds itself up*', 'READY. READY. READY.'],
    hurt: ['*clang*', 'DENT.', '*a bolt rolls away*'],
    low: ['*grinding noises*', 'WARNING. WARNING.', '*leaks*'],
    gloat: ['*whirrs happily*', 'DING!', 'AS CALCULATED.'],
    win: ['RESULT: ME.', '*plays a small tune*'],
    lose: ['*powers down*', 'RECALCULATING.', '*sad whistle*'],
  },
  wild: {
    begin: ['*rustles*', 'Whoooosh.', '*looms politely*'],
    hurt: ['*crackle!*', '*sheds something*', 'Whumph!'],
    low: ['*wilts*', '*flickers*', '*sways badly*'],
    gloat: ['*billows*', '*blooms*', 'FWOOM!'],
    win: ['*settles contentedly*', '*sunbeams*'],
    lose: ['*drifts apart*', '*leaves*', '*a last sigh of wind*'],
  },
}

/** The temper of each look, by temper. Whoever isn't here is gruff. */
const KINDS: Record<Temper, string> = {
  beast: 'savannahLions nightmare grizzlyBears giantSpider crawWurm atog mysticSnake spectralLynx phyrexianRager leviathan thievingMagpie masticore carnophage homarid polarKraken woollyMammoths blurredMongoose '
    + 'killerBees chromeshellCrab clickslither chamberedNautilus huntedWumpus zebraUnicorn teferisImp brushwagg ancientHydra blastoderm wildMongrel blisteringFirecat krosanTusker flametongueKavu glitteringLion '
    + 'spiketailHatchling lesserGargadon skitteringSkirge bullHippo hammerheadShark spittingHydra kezzerdrix muscleSliver baskingRootwalla manOWar ophidian stormCrow kirdApe gargantuanGorilla wolf wrongSheep tollCow deeperPuddle arcboundRavager cosmicLarva',
  noble: 'serraAngel whiteKnight pearledUnicorn jeditOjanen paladinEnVec mirri orderOfLeitbur kangee linSivvi lieutenantKirtar catapultMaster akroma archangel nomadsEnKor phantomNishoba choManno knight honkingWarden leoninAbunas rakshaGoldenCub',
  grand: 'personalIncarnation mahamotiDjinn lordOfAtlantis lordOfThePit shivanDragon spiritmonger serendibEfreet juzamDjinn erhnamDjinn covetousDragon rith nicolBolas solkanar cateranOverlord spiritOfTheNight volrath '
    + 'aboshan draco avatarOfWoe eternalDragon bladewingTheRisen karonaFalseGod alabasterDragon lordOfTresserhorn phage visara dakkonBlackblade saltSphinx reiverDemon',
  sly: 'prodigalSorcerer vesuvanDoppelganger sengirVampire royalAssassin elvesOfDeepShadow ertai orderOfTheEbonHand baronSengir knightOfStromgald tsaboTavoc psychatog ixidor meddlingMage cavernHarpy morphling '
    + 'scornfulEgotist crovaxTheCursed selenia grimLavamancer nekrataal gallowbraid sneakyHomunculus wizard merfolk elf kindStranger convenientWell helpfulSignpost memnarch chitteringRats trinketMage',
  silly: 'goblinBalloonBrigade goblinKing goblinLegionnaire ballLightning phelddagrif goblinWelder derangedHermit bouncingBeebles squee goblinLackey moggFanatic freneticEfreet sporeFrog uktabiOrangutan goblin courier looseBoulder scurryingCourier nimbleCourier perfectPicnic slobadGoblinTinkerer',
  gruff: 'hurloonMinotaur twoHeadedGiant orgg karplusanYeti anabaShaman balthorTheDefiled kamahl balduvianHorde maraxusOfKeld anger brute drifter furnaceBouncer hedgeSergeant',
  gentle: 'llanowarElves aliFromCairo preacher academyRector tradeCaravan motherOfRunes blindSeer giantOyster thallid wallOfBlossoms villager tradewindRider autumnWillow lampkeeper gildedCourier eternalWitness',
  grave: 'hypnoticSpecter livingWall uncleIstvan phyrexianNegator phyrexianPlaguelord nantukoShade facelessButcher skeleton scarecrow nightPorter mephidrossVampire',
  machine: 'jadeStatue clockworkBeast obsianusGolem juggernaut triskelion suChi colossusOfSardia ornithopter workhorse karn golem construct turnstile standingDoor unattendedCrate fabledCourier broodstar platinumAngel darksteelColossus',
  wild: 'airElemental forceOfNature blinkingSpirit wonder genesis nemata krosanCloudscraper forgottenAncient liegeOfTheHollows aquamoeba bogardanPhoenix innocentBush glissaSunseeker',
}
const TEMPERS = new Map(Object.entries(KINDS).flatMap(([temper, looks]) => looks.split(' ').map(l => [l, temper as Temper])))
export const temperOf = (look: string): Temper => TEMPERS.get(look) ?? 'gruff'

/** The few words that are someone's own, by look: said instead of those of their temper. */
export const OWN: Record<string, Partial<Said>> = {
  shivanDragon: { begin: ['I hope you brought marshmallows.'], win: ['Lightly toasted.'] },
  serraAngel: { begin: ['I\u2019ll attack, and I\u2019ll be watching.'] },
  prodigalSorcerer: { gloat: ['Poke.', 'Poke. Poke.'], begin: ['One finger is all I need.'] },
  royalAssassin: { begin: ['Please, do tap something.'] },
  llanowarElves: { begin: ['We do love a head start.'] },
  grizzlyBears: { begin: ['*there are two of them*'], lose: ['*both of them leave*'] },
  giantSpider: { begin: ['Do drop in.'], lose: ['*packs up the web*'] },
  twoHeadedGiant: { begin: ['\u201cI shuffle.\u201d \u201cNo, ME.\u201d'], lose: ['\u201cYour fault.\u201d \u201cYOUR fault.\u201d'], win: ['\u201cI did it!\u201d \u201cWE did it.\u201d'] },
  goblinKing: { begin: ['King goes first! It\u2019s the law!'], lose: ['Treason! Trickery! TREASON!'] },
  goblinBalloonBrigade: { hurt: ['Not the balloon!'], lose: ['*pffffffffft*'] },
  hurloonMinotaur: { begin: ['Moo. No, really. Moo.'] },
  jadeStatue: { begin: ['*pretends to be furniture*'], lose: ['*goes on standing there*'] },
  livingWall: { begin: ['Go on. Lean on me.'], lose: ['The wall has fallen. For you.'] },
  juggernaut: { begin: ['*cannot stop. will not stop*'], lose: ['*stops*'] },
  clockworkBeast: { low: ['*tick\u2026 tick\u2026\u2026 tick*'] },
  colossusOfSardia: { begin: ['*takes a while to sit down*'] },
  ornithopter: { begin: ['*flaps for free*'], gloat: ['*zero damage, with style*'] },
  atog: { begin: ['You going to eat that relic?'], lose: ['Atog eat feelings.'], gloat: ['Nom.'] },
  nicolBolas: { begin: ['I read your mind. Both pages.'], lose: ['This, too, is part of my plan.'], win: ['Checkmate. I\u2019m told it\u2019s cards.'] },
  vesuvanDoppelganger: { begin: ['I\u2019ll have what you\u2019re having.'], lose: ['I was being you. You lost.'] },
  hypnoticSpecter: { gloat: ['Were you holding that?'] },
  sengirVampire: { begin: ['You have such lovely life totals.'] },
  uncleIstvan: { begin: ['Nobody visits Uncle.'], lose: ['Come back! Please come back.'] },
  aliFromCairo: { low: ['One is plenty.', 'Barely a scratch!'] },
  personalIncarnation: { hurt: ['Which of us felt that?'] },
  erhnamDjinn: { begin: ['Watch your step. Forests.'] },
  ballLightning: { begin: ['CantStayLongLetsGo!'], lose: ['*fzzt*'] },
  tradeCaravan: { begin: ['Everything on this camel is for sale.'], lose: ['We never carry cash.'] },
  giantOyster: { begin: ['*opens, slightly*'], lose: ['*shuts*'], win: ['*pearl of a game*'] },
  stormCrow: { begin: ['Caw.'], hurt: ['Caw!'], low: ['Caw\u2026'], gloat: ['CAW.'], win: ['Caw. Caw. Caw.'], lose: ['*caws, in defeat*'] },
  phelddagrif: { begin: ['A hippo for you! And for you!'], lose: ['Everybody gets a hippo!'] },
  karn: { begin: ['I\u2019d rather not hurt you.'], win: ['I am sorry. Are you well?'] },
  squee: { begin: ['Squee here!'], lose: ['Squee be back!'], low: ['Squee done this before.'] },
  derangedHermit: { begin: ['Shh. The squirrels are listening.'], lose: ['The squirrels will hear of this.'] },
  motherOfRunes: { begin: ['Not in the house, dear.'], hurt: ['Mind the runes!'] },
  bouncingBeebles: { begin: ['Boing!'], hurt: ['Boing?'], lose: ['Boing\u2026 boing\u2026 boing\u2026'], win: ['BOING!'] },
  sporeFrog: { begin: ['Ribbit. No fighting.'], lose: ['Croaked.'] },
  thievingMagpie: { begin: ['Shiny?'], gloat: ['Mine.'] },
  blurredMongoose: { begin: ['*was that something?*'], lose: ['*gone already*'] },
  psychatog: { begin: ['*grins with every tooth*'], lose: ['*still grinning*'] },
  scornfulEgotist: { begin: ['I\u2019m worth eight mana, you know.'], lose: ['Eight mana. EIGHT.'] },
  karonaFalseGod: { begin: ['Worship me. Take turns.'] },
  meddlingMage: { begin: ['I name\u2026 you.'], gloat: ['You can\u2019t say that here.'] },
  wildMongrel: { gloat: ['*fetches your life total*'] },
  covetousDragon: { begin: ['Lovely card. Is it heavy?'], lose: ['Take the card. Leave the GOLD.'] },
  workhorse: { begin: ['*clip. clop. click.*'] },
  huntedWumpus: { begin: ['*has never been found before*'] },
  killerBees: { begin: ['Bzzz.'], hurt: ['Bz?!'], low: ['Bzz\u2026'], gloat: ['BZZZZ!'], win: ['*waggle dance*'], lose: ['*buzz off*'] },
  thallid: { begin: ['*grows on you*'] },
  polarKraken: { begin: ['I\u2019ll just put my feet up. All of them.'] },
  chamberedNautilus: { begin: ['*blub, thoughtfully*'] },
  leoninAbunas: { begin: ['Hands where I can see them.'] },
  broodstar: { begin: ['*your belt buckle twitches*'], lose: ['*drops everything, clanking*'] },
  reiverDemon: { begin: ['Is anyone here not in black?'] },
  glissaSunseeker: { gloat: ['*snaps something of yours in two*'] },
  platinumAngel: { begin: ['I cannot lose.'], low: ['I cannot lose. Still.'], lose: ['This is not what it says on me.'] },
  darksteelColossus: { hurt: ['*doesn’t notice*'], lose: ['*is shuffled away, upright*'] },
  arcboundRavager: { begin: ['*eyes your zipper*'], gloat: ['*crunch*'] },
  slobadGoblinTinkerer: { begin: ['Slobad fix game, huh?'], lose: ['Slobad break it a little, huh.'] },
  memnarch: { gloat: ['Memnarch’s now.'], win: ['All of it. Memnarch’s.'], lose: ['Mine. Mine! Give it back!'] },
  chitteringRats: { begin: ['*chitter, chitter*'], gloat: ['You had that already.'] },
  rakshaGoldenCub: { begin: ['Cub is a TITLE.'], win: ['Strike once? I strike twice.'] },
  trinketMage: { begin: ['It’s in here somewhere.'], low: ['Not that one. Not that one.'] },
  mephidrossVampire: { begin: ['Join the family.'], lose: ['*the whole family sighs*'] },
  cosmicLarva: { begin: ['*eats a hill first*'], low: ['*looks about for another hill*'] },
  eternalWitness: { begin: ['Did you drop this?'], lose: ['I shall remember this one.'] },
  honkingWarden: { begin: ['Honk.', 'HONK. That means halt.'], hurt: ['HONK?!'], low: ['honk\u2026'], gloat: ['HONK!', '*hisses, victoriously*'], win: ['None shall pass. Honk.'], lose: ['*steps aside, with dignity*'] },
  cousin: { begin: ['Do try to keep up.', 'These sleeves are silk.'], hurt: ['Mind the coat!', 'How rude.'], low: ['This is a warm-up.', 'My tutor will hear of this.'], gloat: ['Expensive, isn\u2019t it?', 'Ha! The best!'], win: ['Naturally.'], lose: ['I had a bad seat!', 'I want a new deck.'] },
  lampkeeper: { begin: ['Mind the step. All ninety of them.'], hurt: ['Not the lamp!'], low: ['*the light flickers*'], gloat: ['Pinch.', 'Pinch, pinch.'], win: ['Good night, all ships.'], lose: ['*turns the lamp down, and sighs*'] },
  nightPorter: { begin: ['Do you have a reservation?', 'Name? No, the other one.'], hurt: ['That comes off my tip.'], low: ['I\u2019m only bone, you know.'], gloat: ['No vacancies.'], win: ['Checkout is at eleven.'], lose: ['*tries another key*', 'Your room is ready, then.'] },
  furnaceBouncer: { begin: ['You\u2019re not on the list.', 'Not in those shoes.'], hurt: ['Mind the tie.'], low: ['I\u2019m burning low here.'], gloat: ['Sir. SIR.', 'Step back, please.'], win: ['Told you. The list.'], lose: ['\u2026Must be a different list.'] },
  hedgeSergeant: { begin: ['OFF the grass, recruit!', 'Stand up straight! Like a hedge!'], hurt: ['I\u2019ll grow back!'], low: ['Medic! Gardener!'], gloat: ['Snip!', 'Trimmed!'], win: ['Drop and give me twenty. Acorns.'], lose: ['*salutes, and sheds*'], },
  tollCow: { begin: ['Moo. One bundle, please.', '*holds out a bowl*'], hurt: ['Moo!'], low: ['Moo\u2026'], gloat: ['*chews, slowly, at you*'], win: ['*eats your receipt*'], lose: ['*lifts the bar with one horn*'] },
  saltSphinx: { begin: ['Answer me this! \u2026Give me a moment.', 'What walks on four\u2026 no. Three?'], hurt: ['I had it, and you made me lose it!'], low: ['It rhymed, I think.'], gloat: ['Wrong! Whatever it was.'], win: ['The answer was \u2019a sphinx\u2019.', 'It\u2019s always \u2019time\u2019. Or eggs.'], lose: ['Correct. Probably.'] },
  turnstile: { begin: ['EXACT CHANGE ONLY.', '*clunk?*'], hurt: ['NO REFUNDS.'], low: ['OUT OF OR\u2026 DER\u2026'], gloat: ['*CLUNK*', 'INSERT ANOTHER.'], win: ['THANK YOU. NEXT.'], lose: ['*turns, for once*'] },
  standingDoor: { begin: ['Knock, knock.', 'I am NOT ajar.'], hurt: ['Mind the hinges!'], low: ['*creeeak*'], gloat: ['Slam!'], win: ['Closed.'], lose: ['*opens, a little hurt*'] },
  perfectPicnic: { begin: ['Sit! There\u2019s plenty. Of you.', 'Do try the sandwich.'], hurt: ['Not the good china!'], low: ['*the lid droops*'], gloat: ['Chomp.', 'Seconds!'], win: ['Compliments to the guest.'], lose: ['*folds up its own blanket*', 'Ants. It\u2019s always ants.'] },
  deeperPuddle: { begin: ['Blub.', '*periscope goes up*'], hurt: ['*splash!*'], low: ['*periscope goes down*'], gloat: ['Blub BLUB.'], win: ['*bubbles, smugly*'], lose: ['*glug, glug, glug*'] },
  kindStranger: { begin: ['Good day, fellow one person.', 'We\u2026 I mean I\u2019m new in town.'], hurt: ['Ow!\u2019 \u2019Shh!\u2019 \u2019Ow.'], low: ['The middle wants to go home.'], gloat: ['We win! I. I win.', 'Hee. Hee. Hee.'], win: ['Do you have any cheese? Unrelated.'], lose: ['*falls into three*'] },
  looseBoulder: { begin: ['Rock. Just rock.', 'No goblins here! Is rock!'], hurt: ['Ow! says rock.', 'Hey! \u2019Shh! Rocks don\u2019t hey!'], low: ['Rock is a bit scared.'], gloat: ['Rock wins paper!', 'Rolled you!'], win: ['ROCK! ROCK! ROCK!'], lose: ['*four feet run away*'] },
  innocentBush: { begin: ['Berry?', '*holds out a berry*'], hurt: ['*rustles, crossly*'], low: ['*drops all its berries*'], gloat: ['*burps up a boot*'], win: ['Mmm. Juicy.'], lose: ['*pretends to be a bush*'] },
  wrongSheep: { begin: ['Baa. BAA. That\u2019s sheep for hello.', 'Seen any other sheep? Alone?'], hurt: ['Awoo\u2026 baa!'], low: ['*the zip slips*'], gloat: ['Baa-HA-HA!'], win: ['What big life totals you had.'], lose: ['*bleats off*'] },
  convenientWell: { begin: ['Thirsty? Lean in.', 'Make a wish. Closer. Closer.'], hurt: ['*gurgle!*'], low: ['*sounds rather empty*'], gloat: ['Glug.', 'Wish granted. Mine.'], win: ['All\u2019s well.'], lose: ['Well, well. Well.'] },
  unattendedCrate: { begin: ['Sign here.', '*ticks. Probably a clock*'], hurt: ['FRAGILE! It says FRAGILE!'], low: ['*sproing?*'], gloat: ['*SPROING!*', 'Special delivery!'], win: ['*lid claps*'], lose: ['*return to sender*'] },
  helpfulSignpost: { begin: ['You are here. So am I. Awkward.', 'Lost? Good.'], hurt: ['Wrong way!'], low: ['Dead end.'], gloat: ['Told you: this way.'], win: ['Last exit: that way. No, that way.'], lose: ['Keep left. Just leave.'] },
  scurryingCourier: { begin: ['*sits on the parcel to see*'], hurt: ['Eep!'], low: ['*nibbles the string*'], gloat: ['Squeak!'], win: ['Signed for!'], lose: ['*squeaks off, lighter*'] },
  nimbleCourier: { begin: ['Quick, quick, I\u2019m late!'], hurt: ['Whiskers!'], low: ['Oh, my ears.'], gloat: ['Too slow!'], win: ['Delivered! Bye!'], lose: ['*is late somewhere else*'] },
  gildedCourier: { begin: ['No\u2026 need\u2026 to\u2026 rush.'], hurt: ['Mind\u2026 the gold.'], low: ['*goes indoors*'], gloat: ['Express.'], win: ['Right\u2026 on\u2026 time.'], lose: ['*leaves, for the next hour*'] },
  fabledCourier: { begin: ['*stamps, politely*'], hurt: ['*loses a feather*'], low: ['*laces tremble*'], gloat: ['*clicks its heels*'], win: ['*tap dances*'], lose: ['*walks out. both of it*'] },
}

/** A line for a moment, or none for one who says nothing. */
export function line(look: string, moment: Moment, random: () => number): string {
  const own = OWN[look]?.[moment], all = own ?? WORDS[temperOf(look)][moment]
  return all[Math.floor(random() * all.length)]
}
