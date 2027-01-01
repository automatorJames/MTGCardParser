import { type Rival, ROSTER } from '../mobs.ts'

// What each creature is good at, for as long as a small one of its kind goes along with the player. It goes by what the card is:
// its types and what is written on it. What each talent does is in systems/talents.ts, and how it looks in render/shows/talents.ts.

export type Talent = 'climb' | 'swim' | 'drift' | 'trample' | 'scent' | 'coins' | 'light' | 'hush' | 'gallop' | 'awe' | 'ping' | 'woods'

/** What the mirror says of a talent, after the name of whoever has it; and what they say, or do, when first they get to use it. */
export const TALENTS: Record<Talent, { is: string; says: string[] }> = {
  climb: { is: 'goes up first, and lets down a thread. You can walk up any rise, and needn\u2019t jump', says: ['has gone up. There is a thread.', 'holds the other end. Probably.'] },
  swim: { is: 'takes you in tow. You go through water as fast as over land', says: ['has got you. Kick!', 'is home, and wants you to see it'] },
  drift: { is: 'has you by the collar when you jump, and lets you down slowly for as long as you keep going', says: ['has hold of your collar', 'is flapping for two', 'says not to look down'] },
  trample: { is: 'goes through bushes, stumps and stones, and leaves a gap your size', says: ['didn\u2019t see a bush. There was a bush?', 'says sorry to the bush', 'has made a door'] },
  scent: { is: 'can smell whoever lies in wait for you, and points', says: ['has gone quite stiff. That bush.', 'is pointing. It is rude, but useful.'] },
  coins: { is: 'can smell a courier\u2019s purse a mile off. Follow the gold footprints', says: ['smells money. Somebody else\u2019s.', 'has found some footprints it likes'] },
  light: { is: 'shines. After dark you will be able to see where you put your feet', says: ['clears its throat, and is a lamp', 'has been saving this up all day'] },
  hush: { is: 'has a fog of its own, and there is room in it for two. You will be noticed from half as far', says: ['says you were never here', 'puts the fog on'] },
  gallop: { is: 'knows what a road is for, and will race you down it. You go faster on roads', says: ['is on a road! A ROAD!', 'was built for this', 'says last one there is a mule'] },
  awe: { is: 'has kept its old shadow. Anyone weaker than it used to be will run, which is quiet, but you will meet fewer of them', says: ['growled at that creature. It came out rather large.', 'has let its shadow off the lead'] },
  ping: { is: 'pokes whoever runs after you, once, from where it sits. Then it needs a moment', says: ['tapped.', 'poked whoever was chasing you, and is very pleased'] },
  woods: { is: 'asks the trees, and they make room. You can walk through a wood, if slowly', says: ['had a word with the trees', 'is related to that one, on the bark side'] },
}

/** Who has which. */
const WHO: Record<Talent, readonly string[]> = {
  // Reach, and whatever has more hands than it needs: spiders, apes, lizards, and those that are mostly claws.
  climb: ['giantSpider', 'gargantuanGorilla', 'kirdApe', 'uktabiOrangutan', 'karplusanYeti', 'baskingRootwalla', 'clickslither', 'atog', 'psychatog', 'sneakyHomunculus', 'muscleSliver', 'arcboundRavager', 'iwamori', 'adamaro', 'stalkingYeti', 'magusOfTheMoon', 'chameleonColossus', 'sproutingThrinax', 'gravecrawler', 'ruricTharTheUnbowed', 'monasterySwiftspear', 'ruinProcessor', 'ishkanahGrafwidow', 'sramSeniorEdificer', 'doomWhisperer', 'roaleskApexHybrid', 'golosTirelessPilgrim', 'scuteSwarm', 'bruenorBattlehammer', 'toxrillTheCorrosive', 'unctusGrandMetatect', 'overlordOfTheBalemurk', 'lootExuberantExplorer', 'ouroboroid', 'radioactiveSpider', 'guerrillaGorilla'],
  // Merfolk and all that lives in the sea; islandwalk and swampwalk; frogs, snakes and hydras.
  swim: ['lordOfAtlantis', 'leviathan', 'homarid', 'giantOyster', 'polarKraken', 'chromeshellCrab', 'chamberedNautilus', 'aboshan', 'sporeFrog', 'bullHippo', 'hammerheadShark', 'aquamoeba', 'manOWar', 'ancientHydra', 'mysticSnake', 'ophidian', 'solkanar', 'braids', 'wistfulSelkie', 'lorescaleCoatl', 'merfolkSovereign', 'lotusCobra', 'lorthosTheTidemaker', 'sheoldred', 'primordialHydra', 'primeSpeakerZegana', 'tidebinderMage', 'thassaGodOfTheSea', 'polukranosWorldEater', 'kiorasFollower', 'chasmSkulker', 'gurmagAngler', 'theGitrogMonster', 'torrentialGearhulk', 'windingConstrictor', 'kopalaWardenOfWaves', 'muldrothaTheGravetide', 'pteramander', 'godEternalBontu', 'risenReef', 'emryLurkerOfTheLoch', 'charixTheRagingIsle', 'komaCosmosSerpent', 'murktideRegent', 'hullbreakerHorror', 'chromeHostSeedshark', 'tishanasTidebinder', 'psychicFrog', 'kioraTheRisingTide', 'tevalArbiterOfVirtue', 'iceFlan', 'tigerSeal'],
  // Flying, on wings or by hot air, and light enough to hold on to somebody.
  drift: ['stormCrow', 'goblinBalloonBrigade', 'airElemental', 'ornithopter', 'killerBees', 'kangee', 'wonder', 'lieutenantKirtar', 'spiketailHatchling', 'tradewindRider', 'serendibEfreet', 'mahamotiDjinn', 'cavernHarpy', 'freneticEfreet', 'teferisImp', 'skitteringSkirge', 'selenia', 'broodstar', 'meloku', 'oboroBreezecaller', 'arashi', 'isperia', 'avatarOfDiscord', 'mirriTheCursed', 'mulldrifter', 'reveillark', 'swansOfBrynArgoll', 'broodmateDragon', 'emeriaAngel', 'emrakul', 'steelHellkite', 'consecratedSphinx', 'phantasmalDragon', 'oliviaVoldaren', 'restorationAngel', 'talrandSkySummoner', 'duskmantleSeer', 'masterOfTheFeast', 'mantisRider', 'torrentElemental', 'dragonlordOjutai', 'dranaLiberatorOfMalakir', 'angelOfSanctions', 'locustGod', 'saiMasterThopterist', 'arclightPhoenix', 'hydroidKrasis', 'godEternalKefnet', 'sepharaSkysBlade', 'yorion', 'eliteSpellbinder', 'falcoSpara', 'haughtyDjinn', 'atraxaGrandUnifier', 'faerieMastermind', 'eaglesOfTheNorth', 'theGooseMother', 'slickshotShowOff', 'naduWingedWisdom', 'shikoParagonOfTheWay', 'quantumRiddler', 'flyingOctobot', 'maralenFaeAscendant', 'triceratonCommander', 'loreholdTheHistorian', 'giantSizedFlyingAnt', 'ravenhillFlock', 'emrakulTheExigentDoom'],
  // Trample, and great beasts on foot.
  trample: ['juggernaut', 'crawWurm', 'forceOfNature', 'colossusOfSardia', 'orgg', 'woollyMammoths', 'phantomNishoba', 'twoHeadedGiant', 'lesserGargadon', 'krosanTusker', 'huntedWumpus', 'krosanCloudscraper', 'hurloonMinotaur', 'spiritmonger', 'obsianusGolem', 'balduvianHorde', 'clockworkBeast', 'gallowbraid', 'suChi', 'blastoderm', 'darksteelColossus', 'heartlessHidetsugu', 'golgariGraveTroll', 'borborygmos', 'jotunGrunt', 'countrysideCrusher', 'primalcrux', 'thraximundar', 'ulamog', 'wurmcoilEngine', 'blightsteelColossus', 'vorinclex', 'craterhoofBehemoth', 'thragtusk', 'ghorClanRampager', 'savagebornHydra', 'kalonianHydra', 'doomwakeGiant', 'siegeRhino', 'savageKnuckleblade', 'realitySmasher', 'bristlingHydra', 'earthshakerKhenra', 'ghaltaPrimalHunger', 'goreclawTerrorOfQalSisma', 'hogaakArisenNecropolis', 'gemrazer', 'moraugFuryOfAkoum', 'quintorius', 'theTarrasque', 'jetmir', 'phyrexianFleshgorger', 'thaliaAndTheGitrogMonster', 'oliphaunt', 'trumpetingCarnosaur', 'bonnyPall', 'baylenTheHaymaker', 'sandworm', 'badgermoleCub', 'rockSoldiers', 'giganticBigBear'],
  // Dogs, cats and bears, and whatever else goes by its nose.
  scent: ['wildMongrel', 'savannahLions', 'grizzlyBears', 'jeditOjanen', 'spectralLynx', 'blurredMongoose', 'brushwagg', 'kezzerdrix', 'tsaboTavoc', 'leoninAbunas', 'rakshaGoldenCub', 'isamaru', 'watchwolf', 'ohranViper', 'tarmogoyf', 'kitchenFinks', 'wildNacatl', 'masterOfTheWildHunt', 'bloodlordOfVaasgoth', 'packRat', 'fleecemaneLion', 'brimaz', 'shamanOfTheGreatHunt', 'deathmistRaptor', 'tirelessTracker', 'ramunapExcavator', 'ripjawRaptor', 'godEternalOketra', 'rottingRegisaur', 'questingBeast', 'snapdax', 'sarulfRealmEater', 'drizztDoUrden', 'lordSkitterSewerKing', 'alquistProft', 'ocelotPride', 'lootThePathfinder', 'ravenEagle', 'headOfTheHunt'],
  // Goblins, thieves, and those who covet.
  coins: ['thievingMagpie', 'goblinLackey', 'goblinKing', 'goblinLegionnaire', 'goblinWelder', 'squee', 'covetousDragon', 'cateranOverlord', 'slobadGoblinTinkerer', 'kikiJiki', 'teysa', 'vendilionClique', 'goblinGuide', 'creepyDoll', 'krenkoMobBoss', 'obzedat', 'grayMerchantOfAsphodel', 'dragonlordSilumgar', 'oblivionSower', 'thrabenInspector', 'kariZevSkyshipRaider', 'captainLanneryStorm', 'seraphOfTheScales', 'nighthawkScavenger', 'magdaBrazenOutlaw', 'ragavan', 'lordXander', 'bonehoardDracosaur', 'krenkoBaron', 'tinybonesPickpocket', 'deliveryMoogle', 'innerDemonsGangsters'],
  // Fire, angels, clerics, and what glows by itself.
  light: ['serraAngel', 'archangel', 'akroma', 'blinkingSpirit', 'bogardanPhoenix', 'ballLightning', 'blisteringFirecat', 'motherOfRunes', 'academyRector', 'orderOfLeitbur', 'preacher', 'glitteringLion', 'karonaFalseGod', 'platinumAngel', 'cosmicLarva', 'kataki', 'razia', 'akromaAngelOfFury', 'oriss', 'ashlingThePilgrim', 'figureOfDestiny', 'nobleHierarch', 'baneslayerAngel', 'omnathLocusOfMana', 'sunTitan', 'kuldothaPhoenix', 'chandrasPhoenix', 'snapcasterMage', 'thalia', 'avacyn', 'sublimeArchangel', 'archangelOfThune', 'youngPyromancer', 'eidolonOfTheGreatRevel', 'monasteryMentor', 'linvalaThePreserver', 'spellQueller', 'hazoretTheFervent', 'rekindlingPhoenix', 'lyraDawnbringer', 'resplendentAngel', 'aurelia', 'featherTheRedeemed', 'seasonedPyromancer', 'heliodSunCrowned', 'zirda', 'omnathLocusOfCreation', 'galazethPrismari', 'solitude', 'sigarda', 'aoTheDawnSky', 'urzaPrinceOfKroog', 'amaliaBenavidesAguirre', 'kaervekPunisher', 'mabelHeirToCragflame', 'ketramoseTheNewDawn', 'tonberry', 'cosmograndZenith', 'firebendingStudent', 'bitterbloomBearer', 'prismariTheInspiration', 'ironHillsBlacksmith', 'lilianaTheFaultless'],
  // Shroud, fear and shadow; vampires, assassins, and those who come in the night.
  hush: ['nantukoShade', 'autumnWillow', 'hypnoticSpecter', 'sengirVampire', 'baronSengir', 'crovaxTheCursed', 'royalAssassin', 'nekrataal', 'orderOfTheEbonHand', 'elvesOfDeepShadow', 'facelessButcher', 'phyrexianRager', 'chitteringRats', 'mephidrossVampire', 'ninjaOfTheDeepHours', 'inkEyes', 'darkConfidant', 'szadek', 'teferi', 'calciderm', 'venser', 'shriekmaw', 'ashlingTheExtinguisher', 'uril', 'vampireNocturnus', 'vampireNighthawk', 'kalastriaHighborn', 'phyrexianCrusader', 'grandAbolisher', 'geistOfSaintTraft', 'bloodBaronOfVizkopa', 'hushwingGryff', 'jaceVrynsProdigy', 'thoughtKnotSeer', 'rattlechains', 'hauntedDead', 'yahenniUndyingPartisan', 'vonaButcherOfMagan', 'elendaTheDuskRose', 'merfolkMistbinder', 'slimefootTheStowaway', 'thiefOfSanity', 'lavinia', 'lurrus', 'barrinTolarianArchmage', 'cemeteryGatekeeper', 'anjeMaidOfDishonor', 'satoruUmezawa', 'raffine', 'gixYawgmothPraetor', 'rangersOfIthilien', 'talionTheKindlyLord', 'veinRipper', 'mahaItsFeathersNight', 'wanderingRescuer', 'bloodthirstyConqueror', 'hazoretGodseeker', 'moonshadow', 'dreamBeavers', 'unlivingLegionnaire', 'karnArgentDefender'],
  // Horses, those who ride them, haste, and people who live on the road.
  gallop: ['pearledUnicorn', 'zebraUnicorn', 'nightmare', 'workhorse', 'whiteKnight', 'paladinEnVec', 'knightOfStromgald', 'tradeCaravan', 'nomadsEnKor', 'linSivvi', 'anger', 'giantSolifuge', 'haakon', 'norinTheWary', 'timbermare', 'demigodOfRevenge', 'knightOfTheReliquary', 'bloodbraidElf', 'goblinChieftain', 'goblinRoughrider', 'heroOfBladehold', 'urabrask', 'hellrider', 'courserOfKruphix', 'goblinRabblemaster', 'zurgoHelmsmasher', 'kytheonHeroOfAkros', 'stormchaserMage', 'thaliaHereticCathar', 'depalaPilotExemplar', 'morophonTheBoundless', 'cavalierOfFlame', 'gingerbrute', 'anaxHardened', 'seasonedHallowblade', 'adeline', 'halanaAndAlenaPartners', 'goroGoroDiscipleOfRyusei', 'mishraTamerOfMakFawa', 'emberheartChallenger', 'zahurGlorysPast', 'travelingChocobo', 'taxiDriver', 'rabarooTroop'],
  // Demons, the djinn, the dead and the dragons: whoever has only to be seen.
  awe: ['lordOfThePit', 'shivanDragon', 'juzamDjinn', 'nicolBolas', 'rith', 'draco', 'bladewingTheRisen', 'eternalDragon', 'alabasterDragon', 'spiritOfTheNight', 'lordOfTresserhorn', 'phage', 'volrath', 'phyrexianNegator', 'phyrexianPlaguelord', 'avatarOfWoe', 'visara', 'maraxusOfKeld', 'dakkonBlackblade', 'carnophage', 'balthorTheDefiled', 'reiverDemon', 'kokusho', 'kagemaro', 'rakdosTheDefiler', 'korlash', 'oona', 'divinityOfPride', 'progenitus', 'malfegor', 'abyssalPersecutor', 'kozilek', 'graveTitan', 'skithiryx', 'eleshNorn', 'mikaeus', 'griselbrand', 'nefaroxOverlordOfGrixis', 'rakdosLordOfRiots', 'xathridNecromancer', 'stormbreathDragon', 'xenagos', 'obNixilisUnshackled', 'dragonlordAtarka', 'kozilekTheGreatDistortion', 'relentlessDead', 'glorybringer', 'scarabGod', 'gishathSunsAvatar', 'lathlissDragonQueen', 'judith', 'kroxaTitan', 'kaervekTheSpiteful', 'goldspanDragon', 'tiamat', 'ziatora', 'sheoldredApocalypse', 'shivanDevastator', 'mondrakGloryDominus', 'ghaltaAndMavren', 'goddricCloakedReveler', 'aureliaLaw', 'valgavoth', 'twinflameTyrant', 'theSpeedDemon', 'ureniTheSongUnending', 'cosmogoyf', 'spinerockTyrant', 'silverquillTheDisputant', 'ravenousTyrannosaurus'],
  // Tap: one damage to any target. And those who throw, spit or say no.
  ping: ['prodigalSorcerer', 'triskelion', 'anabaShaman', 'moggFanatic', 'kamahl', 'grimLavamancer', 'catapultMaster', 'flametongueKavu', 'spittingHydra', 'masticore', 'ertai', 'meddlingMage', 'nivMizzet', 'gelectrode', 'mangara', 'goldmeadowHarrier', 'qasaliPridemage', 'infernoTitan', 'vexingDevil', 'nivMizzetDracogenius', 'borosReckoner', 'keranosGodOfStorms', 'hornetQueen', 'thunderbreakRegent', 'chandraFireOfKaladesh', 'omnathLocusOfRage', 'walkingBallista', 'scorpionGod', 'urzaLordHighArtificer', 'syrKonradTheGrim', 'terrorOfThePeaks', 'xanatharGuildKingpin', 'bloodthirstyAdversary', 'solphimMayhemDominus', 'orcishBowmasters', 'massacreGirl', 'phlageTitan', 'screamingNemesis', 'zurgoThundersDecree', 'utromScientists', 'stoneGiantOfHighPass', 'gideonTheOathless'],
  // Elves, forestwalk, and those who are trees themselves, or were.
  woods: ['llanowarElves', 'erhnamDjinn', 'mirri', 'derangedHermit', 'nemata', 'forgottenAncient', 'liegeOfTheHollows', 'genesis', 'glissaSunseeker', 'eternalWitness', 'sakuraTribeElder', 'momirVig', 'spectralForce', 'doran', 'mayael', 'vengevine', 'primevalTitan', 'ezuri', 'thrun', 'stranglerootGeist', 'deathriteShaman', 'trostani', 'voiceOfResurgence', 'eidolonOfBlossoms', 'nissaVastwoodSeer', 'rashmiEternitiesCrafter', 'channelerInitiate', 'llanowarEnvoy', 'emmara', 'uroTitan', 'elderGargaroth', 'dina', 'chatterfang', 'oldStickfingers', 'kodamaOfTheWestTree', 'llanowarLoamspeaker', 'veneratedRotpriest', 'zimoneAndDina', 'agathaOfTheVileCauldron', 'theMycotyrant', 'bristlyBill', 'doranBesiegedByTime', 'witherbloomTheBalancer'],
}

/** Those who have no talent that is of use to anybody, and mean well. */
export const MEANS_WELL: Record<string, string> = {
  phelddagrif: 'would love to help. It helps everyone you meet, too, so it comes to nothing',
  livingWall: 'is a wall. It has walked further today than any wall ever has, and all for you',
  wallOfBlossoms: 'smells nice. That is all, and it is plenty',
  thallid: 'is growing something for you. It will be ready in the spring',
  jadeStatue: 'can stand perfectly still. It is showing you now',
  karn: 'could go through that bush, and won\u2019t. It might be somebody\u2019s',
  vesuvanDoppelganger: 'does an impression of you. The nose is wrong',
  morphling: 'can do anything at all, and can\u2019t decide',
  bouncingBeebles: 'bounces. You had hoped it might be catching',
  aliFromCairo: 'says that nothing can happen to you while he is here. Nothing does',
  uncleIstvan: 'has brought his axe, in case there is wood',
  choManno: 'has never been hurt by anything, and recommends it',
  scornfulEgotist: 'has a very great talent. You wouldn\u2019t understand it',
  blindSeer: 'has seen how all this ends, and would rather not say',
  ixidor: 'has imagined a much better road, just over there',
  personalIncarnation: 'would take a blow for you, if anyone were to aim at it',
  memnarch: 'has counted your buttons, and says that they are his',
  trinketMage: 'has just the thing for this, and it is very small',
  hokori: 'has sat down on your lands, to keep them warm',
  grandArbiterAugustin: 'has fined you for jumping. You may appeal in the spring',
  arcumDagsson: 'is building you a horse out of brass. So far it is a clock',
  stuffyDoll: 'is very good to hug, if you mind the pins',
  maralen: 'would fetch you whatever you wanted, but it would hurt, and it is fond of you',
  reaperKing: 'has scared off every crow for a mile. You had nothing against crows',
  etherswornCanonist: 'allows you one mistake a day, and you have had today’s',
  masterTransmuter: 'could turn your spoon into something wonderful, if only you had brought a spoon',
  stoneforgeMystic: 'has found the right sword for you, and will tell you which hill it is in',
  wallOfOmens: 'knows what is coming, and would stand in front of it for you, if only it were faster',
  frostTitan: 'has frozen the road, so that you can slide down it. The road goes up',
  jinGitaxias: 'has had seven ideas about how to help you, and you would not like any of them',
  championOfTheParish: 'is as brave as there are people standing behind him, and so far that is you',
  masterOfCruelties: 'could easily help you, and has told you so, and is now watching your face',
  painSeer: 'knows just what would help you, and will say so as soon as it stops hurting',
  tasigurTheGoldenFang: 'would be glad to help you, as soon as somebody has helped him up',
  lilianaHereticalHealer: 'has brewed something for your health, and the crows have come to watch you drink it',
  ulamogTheCeaselessHunger: 'has been looking hungrily at the road ahead. There used to be more of it',
  emrakulThePromisedEnd: 'has offered to be you for a day, and to give you the next one to get over it',
  padeemConsulOfInnovation: 'has inspected your boots, and awarded them third prize',
  hapatraVizierOfPoisons: 'has a snake for every trouble you have, and you would sooner keep the trouble',
  tetzimocPrimalDeath: 'has put a small mark on everyone who might trouble you, and also, by mistake, on you',
  goblinChainwhirler: 'will clear the road for you, as soon as you have found something to lie down behind',
  nicolBolasTheRavager: 'has a plan, and you are in it. It is going very well, and that is all you may know',
  yawgmothThranPhysician: 'has offered to make you better, and is writing a list of the parts you won’t be needing',
  gildedGoose: 'has laid you an egg for the road. It is solid gold, and you had hoped for breakfast',
  thassasOracle: 'has looked into a pearl, seen the very best way for you, and dropped the pearl',
  draugrNecromancer: 'would gladly lend you a hand, and has several put by, on ice',
  zimone: 'has worked out the shortest way there, and it only goes through four walls',
  grief: 'has taken the one thing you would have missed, and says that it will carry it for you',
  triskaidekaphile: 'would be able to help if there were thirteen of you, and has counted you twice',
  jinGitaxiasProgressTyrant: 'has improved you while you slept, and will say where once it stops itching',
  jodahUnifier: 'has sent for all his friends to help you, and they are still settling who goes first',
  cityscapeLeveler: 'has cleared the road for you, and also the town that it went to',
  delightedHalfling: 'has a present for you. It is your own left boot, but it is beautifully wrapped',
  emrakulTheWorldAnew: 'would love to help, and has brought everyone you know, who would love to help it',
  ygraEaterOfAll: 'has agreed not to eat you until you get there, and keeps asking how far it is',
  fearOfMissingOut: 'would be a great help, but has heard that there’s a better walk on somewhere else',
  sireOfSevenDeaths: 'would love to hold your hand, and has seven to do it with. You have only the two',
  betorKinToAll: 'is adding up how tough you all are, and has got as far as your knees',
  starfieldVocalist: 'is singing, so that nobody will hear you coming. They have all come out to listen',
  cityPigeon: 'would carry a letter for you, but it has just met somebody with a sandwich',
  transdimensionalBovine: 'would gladly give you a ride, and keeps looking behind itself for somewhere to put you',
  quandrixTheProof: 'has proved that you’re there already, and is waiting for you to notice',
  crowdOfTrueBelievers: 'cheers at every step you take, and has told the whole road that you’re coming',
  codieRavenousCodex: 'has read the only map there is of this place, and says that it was delicious',
}

let known: Map<string, Talent> | null = null
/** What a creature lends, by its look, or null for one that only means well. */
export function talentOf(look: string): Talent | null {
  known ??= new Map((Object.keys(WHO) as Talent[]).flatMap(t => WHO[t].map(l => [l, t] as [string, Talent])))
  return known.get(look) ?? null
}
/** What the mirror says of it, after its name. */
export const lends = (look: string): string => { const t = talentOf(look); return t ? TALENTS[t].is : (MEANS_WELL[look] ?? 'means well') }
/** How strong one of its kind is when it is full grown. */
export const rankOf = (look: string): number => (ROSTER as Rival[]).find(k => k.look === look)?.strength ?? 0
