import { ROSTER } from '../world/mobs.ts'

// What sort of creature sits down, which is what the first two beats of a showdown tell (stings.ts).

export type Kind = 'beast' | 'dragon' | 'grave' | 'knight' | 'machine' | 'spell' | 'sea' | 'rowdy' | 'air' | 'wood'

/** Everybody one can have a duel with, by the name of the creature, and those who hold a pass or a keep, or lodge in one, by their key. A new one that isn't here is a beast. */
const WHO: Record<Kind, string> = {
  beast: `quibble; nana; gnaw; Mirri, Cat Warrior; Phelddagrif; Gargantuan Gorilla; Savannah Lions; Grizzly Bears; Giant Spider; Craw Wurm; Atog; Mystic Snake; Spectral Lynx; Kird Ape; Woolly Mammoths; Karplusan Yeti; Blurred Mongoose; Phantom Nishoba; Jedit Ojanen;
    Killer Bees; Clickslither; Krosan Cloudscraper; Hunted Wumpus; Brushwagg; Blastoderm; Psychatog; Wild Mongrel; Krosan Tusker; Blistering Firecat; Flametongue Kavu; Glittering Lion; Lesser Gargadon; Spore Frog; Bull Hippo; Kezzerdrix;
    Muscle Sliver; Basking Rootwalla; Uktabi Orangutan; Ophidian; Bouncing Beebles; Trade Caravan; Zebra Unicorn; Pearled Unicorn; Toll Cow; Wrong Sheep; Honking Warden; Salt Sphinx; Perfect Picnic; Gilded Courier; Scurrying Courier;
    Her Majesty the Sliver Queen; Spitting Hydra; Ancient Hydra; Raksha Golden Cub; Cosmic Larva; Isamaru, Hound of Konda; Watchwolf; Giant Solifuge; Ohran Viper; Stalking Yeti; Calciderm; Tarmogoyf; Shriekmaw; Chameleon Colossus`,
  dragon: 'Rith, the Awakener; Shivan Dragon; Nicol Bolas; Covetous Dragon; Draco; Eternal Dragon; Bladewing the Risen; Alabaster Dragon; Kokusho, the Evening Star; Niv-Mizzet, the Firemind',
  grave: `ossric; lint; Lord of Tresserhorn; Royal Assassin; Sengir Vampire; Nightmare; Hypnotic Specter; Lord of the Pit; Spiritmonger; Phyrexian Rager; Uncle Istvan; Phyrexian Negator; Carnophage; Order of the Ebon Hand; Baron Sengir; Knight of Stromgald;
    Tsabo Tavoc; Balthor the Defiled; Phyrexian Plaguelord; Sol'kanar the Swamp King; Phage the Untouchable; Cateran Overlord; Spirit of the Night; Volrath the Fallen; Visara the Dreadful; Avatar of Woe; Skittering Skirge; Crovax the Cursed;
    Nantuko Shade; Faceless Butcher; Nekrataal; Gallowbraid; Old Tallow; Big Agnes; Sir Mortimer the Late; Night Porter; Reiver Demon; Chittering Rats; Mephidross Vampire; Hokori, Dust Drinker; Ink-Eyes, Servant of Oni; Kagemaro, First to Suffer; Golgari Grave-Troll; Szadek, Lord of Secrets; Teysa, Orzhov Scion; Rakdos the Defiler; Haakon, Stromgald Scourge; Mirri the Cursed; Korlash, Heir to Blackblade; Demigod of Revenge; Ashling, the Extinguisher`,
  knight: `reveille; oswin; Cho-Manno, Revolutionary; Lin Sivvi, Defiant Hero; White Knight; Goblin Legionnaire; Paladin en-Vec; Order of Leitbur; Dakkon Blackblade; Lieutenant Kirtar; Catapult Master; Nomads en-Kor; Ali from Cairo; Preacher; Academy Rector; Personal Incarnation; Mother of Runes; Hedge Sergeant;
    Dame Prudence Upright; Nimble Courier; Leonin Abunas; Iwamori of the Open Fist; Kataki, War's Wage; Grand Arbiter Augustin IV; Oriss, Samite Guardian; Goldmeadow Harrier; Figure of Destiny`,
  machine: `rexTacet; cuckoo; lintel; gormagog; Karn, Silver Golem; Jade Statue; Living Wall; Clockwork Beast; Obsianus Golem; Juggernaut; Triskelion; Su-Chi; Colossus of Sardia; Ornithopter; Masticore; Workhorse; Turnstile; Lampkeeper; Standing Door; Unattended Crate; Convenient Well; Helpful Signpost;
    Loose Boulder; Mother Crucible; Fabled Courier; Darksteel Colossus; Arcbound Ravager; Arcum Dagsson; Stuffy Doll`,
  spell: `Ertai, Wizard Adept; Ixidor, Reality Sculptor; Prodigal Sorcerer; Vesuvan Doppelganger; Blind Seer; Sneaky Homunculus; Meddling Mage; Morphling; Scornful Egotist; Goblin Welder; Grim Lavamancer; Anaba Shaman; Deranged Hermit; Kind Stranger; Miscellaneous; Miss Fathom; Memnarch; Trinket Mage; Meloku the Clouded Mirror; Dark Confidant; Gelectrode; Momir Vig, Simic Visionary; Teferi, Mage of Zhalfir; Mangara of Corondor; Braids, Conjurer Adept; Magus of the Moon; Venser, Shaper Savant; Ashling the Pilgrim; Maralen of the Mornsong; Oona, Queen of the Fae`,
  sea: `quorum; ninth; percival; ottoline; Aboshan, Cephalid Emperor; Lord of Atlantis; Leviathan; Homarid; Giant Oyster; Polar Kraken; Chromeshell Crab; Chambered Nautilus; Hammerhead Shark; Aquamoeba; Man-o'-War; Admiral Puddle; Deeper Puddle; Broodstar; Mulldrifter; Wistful Selkie`,
  rowdy: `simmer; temper; brimble; Squee, Goblin Nabob; Kamahl, Pit Fighter; Balduvian Horde; Goblin Balloon Brigade; Hurloon Minotaur; Goblin King; Two-Headed Giant of Foriys; Orgg; Goblin Lackey; Mogg Fanatic; Maraxus of Keld; Anger; Ball Lightning; Furnace Bouncer; Captain Kaboom’s Nephew; Slobad, Goblin Tinkerer; Kiki-Jiki, Mirror Breaker; Heartless Hidetsugu; Adamaro, First to Desire; Borborygmos; Jötun Grunt; Norin the Wary; Countryside Crusher; Kitchen Finks`,
  air: `vesper; Selenia, Dark Angel; Kangee, Aerie Keeper; Akroma, Angel of Wrath; Karona, False God; Storm Crow; Serra Angel; Air Elemental; Mahamoti Djinn; Serendib Efreet; Juzám Djinn; Erhnam Djinn; Thieving Magpie; Blinking Spirit; Wonder; Teferi's Imp; Frenetic Efreet; Cavern Harpy; Spiketail Hatchling; Tradewind Rider; Archangel; Bogardan Phoenix; Platinum Angel; Ninja of the Deep Hours; Oboro Breezecaller; Razia, Boros Archangel; Isperia the Inscrutable; Avatar of Discord; Akroma, Angel of Fury; Reveillark; Vendilion Clique; Swans of Bryn Argoll; Divinity of Pride`,
  wood: `quercus; Nemata, Grove Guardian; Llanowar Elves; Force of Nature; Elves of Deep Shadow; Thallid; Autumn Willow; Genesis; Forgotten Ancient; Wall of Blossoms; Liege of the Hollows; Innocent Bush; Grandfather Turnip; Lady Bramblewick; Glissa Sunseeker; Eternal Witness; Sakura-Tribe Elder; Arashi, the Sky Asunder; Spectral Force; Timbermare; Doran, the Siege Tower; Reaper King; Primalcrux`,
}
const KIND = new Map(Object.entries(WHO).flatMap(([kind, names]) => names.split(';').map(n => [n.trim(), kind as Kind])))
const NAME = new Map(ROSTER.map(r => [r.look, r.name]))

/** Of the creature whose deck it is, or whose looks it has, or of that name: whichever is known. */
export const kindOf = (...known: (string | null | undefined)[]): Kind => {
  for (const k of known) { const kind = k && (KIND.get(k) ?? KIND.get(NAME.get(k) ?? '')); if (kind) return kind }
  return 'beast'
}
/** Whether anybody has said what it is. */
export const isKnown = (name: string): boolean => KIND.has(name)
