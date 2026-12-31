// What the towns' card shops are called, land by land, and what the sign with the name is like: the shape of its board, the colors of the board, its rim and its letters, the picture on it and the lettering (art/houses/signs.ts).
// The nth town of a land has the nth, so that no two of a world are alike, and there are as many as a land has towns in any of the known maps (map/seeds.ts). Add at the end of a land: in the middle, every town after it would have another shop.

export type Shape = 'plank' | 'shield' | 'scroll' | 'stern' | 'oval' | 'arch' | 'coffin' | 'stone' | 'toadstool' | 'leaf' | 'pennant' | 'barrel' | 'cog' | 'neon' | 'ticket' | 'book' | 'fish' | 'bone' | 'saw' | 'cloth' | 'log' | 'arrow' | 'plate' | 'card' | 'wave' | 'anvil'
/** plain; with feet; as an old book; heavy; leaning; dancing; with a shadow behind; and in tubes that shine. */
export type Lettering = 'plain' | 'serif' | 'gothic' | 'bold' | 'slant' | 'dance' | 'shadow' | 'neon'
export interface StoreSign { name: string; shape: Shape; board: string; rim: string; ink: string; emblem: string; letters: Lettering }

const signs = (all: string): StoreSign[] => all.trim().split('\n').map(line => {
  const [name, rest] = line.trim().split(' | '), [shape, board, rim, ink, emblem, letters] = rest.split(' ')
  return { name, shape: shape as Shape, board: `#${board}`, rim: `#${rim}`, ink: `#${ink}`, emblem, letters: letters as Lettering }
})

export const STORES: readonly (readonly StoreSign[])[] = [
  signs(`
    The Long Table | plank 7a4a2e e2b33c fff3d0 table serif
    The Squared Deck | card f6efdf b03a2e 3a2a40 deck bold
    Banner & Bracket | cloth 2f5a9a e2b33c fff3d0 banner serif
    The Fair Shuffle | shield f3e8cd c9973a 6a2f2a scales serif
    First Strike Hall | shield a8322c e2b33c fff3d0 fist gothic
    The Fourth Copy | plank 3f6f5a f3e8cd fff3d0 four bold
    Good Order | scroll f3e6c0 b8862a 4a2f6a medal gothic
    The Sunday Guild | arch 4a86c0 f4c644 fff6d8 sun shadow
    Vigilance House | oval 24385f d9c48a ffe9a8 eye serif
    The Honest Cut | card fff6e0 2f6a8a 24385f cut plain
    Dawn & Discard | arch e88a5a f4d27a 4a1f3a dawn slant
    The Tidy Sideboard | plank dcc793 7a4a2e 4a2a1e drawers plain
    Bannerman’s | cloth b03a2e f4d27a fff3d0 helm gothic
    The Upright Pile | arch 5a7a3a f3e8cd fff3d0 pile bold
    Round Four | oval 8a2f4a f4c644 fff3d0 die bold
    The Polished Coin | oval 3a2f28 f4c644 ffd96a coin shadow
    The Third Bell | arch f3e8cd 8a6a45 7a3a1e bell serif
    Match Slip House | ticket f8f2e2 3a6a9a 2a3a5a slip plain
    The Sworn Deck | book 6a2438 e2b33c fff3d0 palm gothic
    The White Border | card ffffff c9c0a8 2a2030 card serif
    Crown & Commons | pennant 5a3078 f4c644 ffe9a8 crown serif
    The Early Draw | plank f0c97a a8322c 7a1f1e rooster dance
    Lance & Library | book 2a4a3a d9c48a fff3d0 book serif
    The Shining Sleeve | ticket 2f78a8 fff3d0 fffbe0 shine shadow
    The Good Knight | shield f8f2e2 2a2030 2a2030 knight gothic`),
  signs(`
    Low Tide Lots | wave 2f78a8 e8f4f4 ffffff wave bold
    The Damp Sleeve | oval bfe2ea 24508a 24508a drop dance
    Going, Going, Gull | plank f3efe2 d8603a 24508a gull slant
    The Drawn Card | card 28548a f0e0b0 fff3d0 card serif
    Third Time Tide | wave 1f3a5a f0e0b0 ffe9a8 moon slant
    The Floating Counter | stern c84a4a fff3d0 ffffff buoy bold
    Untapped Islands | plank f0dca0 3f9aa8 1f5a6a island plain
    Bubble & Bid | oval 3f9aa8 d8f4f4 ffffff bubbles dance
    The Leaky Vault | barrel 7a5a3a e2b33c fff3d0 chest bold
    Deep Draw | fish 3a2a5a 9462cc e8d8ff octopus shadow
    The Second Wave | wave 2a8a8a fff3d0 ffffff wave slant
    Barnacle & Sons | stern 24405a d9c48a fff3d0 shell serif
    The Bottled Bid | scroll f0e2b8 3f9aa8 5a3a24 bottle slant
    Neap & Spring | oval 24385f 98e0f2 d8f4ff moon serif
    The Dry Shelf | plank f4e4c0 d64a3c a83228 umbrella plain
    Anchor Lots | stern 2a5a7a e2b33c ffe9a8 anchor bold
    The Patient Pearl | oval f4e6f0 9462cc 5a3a7a pearl serif
    Ebb & Auction | plank 28548a e8b83a fff3d0 gavel serif
    The Seventh Card | card f3efe2 2f78a8 24508a fan bold
    The Lucky Herring | fish 6fb4d8 24508a 12305a fish bold
    The Blue Counter | ticket 24508a 98e0f2 ffffff chip bold
    Salt & Sleeves | wave e8f0ec d8603a a83a28 crab plain
    The Slow Boat | stern 7a4a2e f0e0b0 fff3d0 boat serif
    The Whale’s Share | fish 28548a b9d8dc ffffff whale dance
    The Dripping Oar | plank 9cc4d0 24508a 1f3a5a boat plain`),
  signs(`
    No Questions | plank 2b2736 9462cc e8d8ff mask plain
    The Second Owner | oval 4a4054 a8f07a d8ffc0 ghost serif
    Moulder’s | stone a498b0 2f2735 2b2036 spider gothic
    The Graveyard Shift | stone 6e6a80 3a3148 f0ecff grave gothic
    Slightly Foxed | book 6a3a24 e8a85a fff0d8 fox serif
    The Back of the Cart | plank 5c4038 b88a3a ffe9b8 cart slant
    Lost & Pawned | ticket 3a5a4a d9c48a fff3d0 ring serif
    The Bent Raven | saw b09cba 2b2736 1d1a2a raven gothic
    Unclaimed | ticket e6d8b0 8a3a3a 5a2424 suitcase bold
    Three Bronze Balls | arch 2f3a4a c08a3a f0c878 balls serif
    The Quiet Drawer | plank 46503a b8b09a e8e4c8 drawers plain
    Nearly New | card 938c7a f3e8cd 3a2f28 patched dance
    The Late Mr. Moulder | stone 7a8078 2c3a3e 1f2a2c tophat serif
    Candle & Ledger | book 4a2438 f0c878 ffe9b8 candle gothic
    The Spare Key | oval 54405f f4c644 ffe08a key slant
    Good as Gone | saw 3a2a5a a8f07a c8ff9a bat dance
    The Long Loan | scroll d8ccb0 5a3d78 4a2a5a hourglass gothic
    Previously Loved | oval 8a3a4a f4c0c8 fff0f0 heart slant
    The Last Offer | coffin 4a3a2e d8c8a8 fff0d0 skull gothic
    The Midnight Draw | arch 1d1a3a f4d27a ffe9a8 moon gothic
    Crypt & Commons | coffin 3a3f4a a8f07a d8ffc0 coffin gothic
    The Empty Grave | stone 8a8478 46503a 2b2a20 shovel gothic
    The Kind Skeleton | bone f3ead4 8a7a66 4a3a4a bones dance
    Raven & Rares | saw 2c3a3e d8b84a ffe9a8 feather serif
    The Borrowed Coffin | coffin 5a2f3a e8b0a0 ffe8e0 key serif`),
  signs(`
    Hammer & Dice | anvil 5d6470 2a2030 ffe0a0 hammer bold
    The Hot Table | plank 7a2f26 f4a040 ffe08a flame bold
    Haste Makes | arrow d84a2a ffe08a ffffff boot slant
    The Singed Corner | card f3e2c0 3a2020 7a2f1e singed plain
    Burnt Commons | saw 3a2624 ec8a3c ffc070 match dance
    Anvil Odds | anvil 3f4450 c0c8d0 ffffff anvil bold
    Double or Cinders | cloth 2a2030 d64a3c ffb060 die slant
    The Smoking Deck | oval 5a4a4a d8c8b8 fff0e0 smoke shadow
    Sparks & Sons | plate a2412a f4c644 fff0a0 spark bold
    First to Shout | arrow f4c644 a2412a 7a1f1e mouth bold
    The Loud Table | pennant b8391f ffe08a ffffff horn bold
    Cinder & Coin | oval 2a2030 ec8a3c ffc070 coin serif
    The Scorched Sleeve | ticket dcae84 5a2c1e 5a1f1a singed dance
    Tongs & Tokens | plate 5c4a48 dcae84 ffe8c8 tongs plain
    The Quick Attack | arrow 3a7a80 ffe08a ffffff bolt slant
    Ember Lots | neon 2a1a20 d64a3c ff9a4a flame neon
    The Dented Die | plank e2bf98 7a2f26 8a2a20 d20 dance
    Spitfire Singles | pennant 5a1f2a f4a040 ffd070 dragon gothic
    The Last Match | plank f0d8a8 b8391f 5a2f2a match serif
    Boom & Bust | oval 2f3440 f4c644 ffe08a bomb dance
    The Lightning Deal | arrow 4a2a6a f4c644 ffe98a bolt bold
    Dragon & Daughters | shield 7a2436 e2b33c ffe9b8 egg serif
    Red Hot Rares | neon 3a1418 f4c644 ff6a4a chili neon
    The Goblin Discount | saw 5a7a3a f4c644 fff3a0 goblin dance
    The Second Spark | plate 8a4a2a ffd070 ffe9a8 spark serif`),
  signs(`
    The Swapping Bough | log c49a64 5d4527 3f2a1a swap plain
    Leaf for Leaf | leaf 5f9a48 2f5a2c fff8d0 leaf serif
    The Mossy Binder | book 4f7a35 c8b878 f4ffd0 book dance
    Up & Over | log b88a5a 4f3a22 3a2414 ladder bold
    Fair Branch | log 7a5a3a c8d080 fff3d0 scales serif
    The Turning Leaf | leaf d88a2f 8a3a1e fff0c8 autumn slant
    Nest of Commons | oval 8a6a45 e8dcb0 fff8e0 nest plain
    Acorns Accepted | plank dccfa6 5a7a3a 4a3018 acorn bold
    The Long Climb | log 9a7a4a 35603a fff3d0 snail serif
    Root & Trade | plank 5d4527 b9a0d8 f0e4ff turnip dance
    The Hollow Counter | toadstool 8a5a34 fff3d0 fff3d0 owl plain
    Bark & Barter | log d0a870 7a4a2e 4a2414 dog dance
    The Second Ring | oval d8b480 6a4524 4a2a14 rings serif
    Fern & Fetch | leaf 35603a 9ad070 e0ffb8 fern slant
    The Low Branch | log 6a8a4a 3a2a18 fff8d0 bird plain
    Moss Has It | toadstool c8432f fbf4e2 ffffff toadstool dance
    The Green Ledger | book 2f5a3a d8c070 e8ffc0 letter gothic
    Bramble Lots | saw 4a2a5a 5f9a48 f0d8ff berry gothic
    The Tall Stack | arch 3f6a8a e8dcb0 ffffff pile bold
    The Old Oak Deck | leaf 6f8f3e 5d4527 fffbe0 tree gothic
    Mushroom & Mana | toadstool 8a5aa0 fbf4e2 fff0ff toadstool serif
    The Giant Growth | leaf 4f9a48 fff08a ffffff sprout bold
    Bear & Binder | plank 7a4a2e e8c878 fff0d0 bear bold
    The Deck Garden | cloth 9ad070 c8503a 3a4a1e pot slant
    The Early Acorn | toadstool d88a2f fbf4e2 fff8e0 acorn plain`),
  signs(`
    Knit One, Draw Two | cloth b05a7a f0dce8 fff4fa yarn plain
    The End of the Thread | ticket e8dce4 6f5a80 5a3a6a spool slant
    The Warm Deck | oval a8443a f0dcc0 fff3e0 mug dance
    Purl & Priority | cloth 566a86 e8e0f0 ffffff needles serif
    The Woolly Mulligan | oval 8aa05a fff8f0 ffffff sheep dance
    Dropped Stitches | cloth 7a8a52 f0e8c0 fffbe0 sock slant
    The Spare Button | oval 4f7f8a dcd0d2 ffffff button bold
    Heather & Holo | saw 8f6088 f0c8e8 fff0ff flower serif
    The Long Scarf | pennant a84a5a ffe0a8 fff3d0 scarf bold
    Wool Over Coin | plank 5a4a5a e0c070 ffe9a8 sheep serif
    Thistle & Token | shield 5a7a5a d8a8e0 fff0ff thistle gothic
    The Windy Shelf | arrow ebe0cd 6f5a80 54465a windmill slant
    Mist & Mana | wave 6a7a98 e0e8f4 ffffff cloud serif
    The Sheepish Deck | card f0e8e0 7a4a5a 5a2f44 sheep plain
    The Good Umbrella | arch 3a4a6a e0a8c0 fff0f8 umbrella serif`),
  signs(`
    The Dig | plank d8b888 6a4a30 5a2f1a shovel bold
    The Frog Has a Lease | scroll f8f0d8 5a9a78 2a5a4a frog serif
    Card Strata | plate c88a5a 7a4a34 fff3e0 layers bold
    Bones & Boosters | bone f8f0dc 8a7a66 7a3a2a bone bold
    The Third Layer | ticket 5a8a98 efe7d7 ffffff layers serif
    Mint Under Sand | leaf 8ad0b0 3a7a68 1a4a40 mint slant
    The Dry Layer | plank f0c878 bf6a44 7a3420 sun plain
    Sift & Sort | oval 8a6a50 f0e0b8 fff3d8 sieve dance
    The Salted Shelf | wave e8eef0 4f8f8c 2a5a60 shaker plain
    Pan & Pick | plate 6a6a72 e8c878 ffe9a8 pick bold
    The Fossil Deck | stone cfc5b2 6a5a4a 4a3a2e shell gothic
    Salt Flat Singles | arrow 4f8f8c fff3d8 ffffff lizard slant
    The Buried Rare | plank 7a5638 f4c644 ffe08a chest shadow
    Ribs & Rares | bone efe3c8 6a4a3a 4a2a24 skull gothic
    The Cool Cellar | arch 3a6a78 c8fff0 e8fffa mint serif`),
  signs(`
    Sorting Office No. 1 | plate 24405a c9954a ffe9b8 letter plain
    The Ten-Fifteen | oval f6efdf 4f4438 3a2f28 clock serif
    Cogs & Commons | cog 8f5230 e8b060 fff0d0 cog bold
    The Right Drawer | arrow c9a060 5a3a24 4a2414 drawers plain
    Sprocket’s | cog 3f5a5a c9954a ffe0a0 wrench bold
    Platform Two | plate 1f3a5a f6efdf ffffff train bold
    The Left Drawer | plank 5a3a24 c9a060 ffe9b8 drawers slant
    Belt & Binder | ticket 6a3a2a e8c878 fff0d0 book bold
    The Greased Wheel | cog 5d5a50 f4c644 ffe98a oilcan dance
    Return to Sender | card f3e6c8 b03a2e a02a22 letter bold
    The Brass Binder | book b8862a 5a3a1e 3a2010 book gothic
    Steam & Sleeves | plate b5643a f0e0c8 fff8e8 kettle serif
    The Clockwork Deck | oval 2f2a28 c9954a ffd890 windup serif
    Valve & Vault | cog a3412c e8d8b8 fff3e0 valve plain
    The Night Shift | neon 1f2430 c9954a 8ff0d0 bulb neon`),
  signs(`
    Slot Seven | neon 1f2a3a d64a3c ffd84a seven neon
    Insert Coin | neon 241f3a cf9f4c 7ae8ff slot neon
    The Flap | plate 9ab0b8 5a6480 24303f flap bold
    Vend 8 | neon 1a2f30 5f9a90 9affc0 ball neon
    Push to Begin | plate ebe8e0 d64a3c 8f2a2c push bold
    Exact Change | ticket 4f8a88 f4e8c0 ffffff coins plain
    Button Three | oval 5a6480 f4c644 ffffff push bold
    The Hopper | oval 7ac0a0 fff8f0 1f4a3a rabbit dance
    Out of Order, Mostly | saw f4c644 3a3a40 2a2030 wrench dance
    The Second Slot | plate 5a4a7a d3d4d6 ffffff slot shadow
    Coins Only | neon 2f1f2a f4c644 ffb0e0 coin neon
    The Silver Slot | shield c8d0d8 5a6480 24385f star serif
    The Deck Machine | cog 5a6a80 e8e4d8 ffffff robot bold
    Press Any Button | neon 20243a 8ad0f0 ff9ad0 bulb neon
    Change Given | plank c49a4c f8f2e0 3a2a10 coins serif`),
]

/** What the nth town of a land has over its card shop. If a land ever has more towns than there are names, the rest go by the town. */
export function signOf(region: number, nth: number, town = 'The Other'): StoreSign {
  const all = STORES[region] ?? STORES[0]
  return all[nth] ?? { ...all[(nth * 7) % all.length], name: `${town} Cards` }
}
