# Sibling sweep backlog

A retroactive audit (2026-12-18) of the playtest-era fixes (engine rounds 898–988 and their override files) asked of each fix: did it correct the pattern, or only the card that showed it? Six read-only audits classified about 377 fixes: roughly 285 general, 57 narrow, 12 fallback and 23 overrides. Below are the confirmed sibling gaps: cards that share the defect a past fix addressed but aren't reached by it. Each was found by a corpus query on `lower-r15/rules.jsonl` plus the code condition that misses it. None was seen misplaying in a game, so each needs a test before its fix. The per-fix tables and query scripts are in `scratch/sweep/` (untracked).

Work these as engine rounds alongside the playtest batches, biggest first, and strike them here as they land. New gaps from the per-round sibling sweep (PLAYTEST-LOOP.md step 4) go here too when they aren't fixed in the same round.

## Engine and lowering

| Cards | From | Gap | Root fix |
|---|---|---|---|
| ~~~938~~ | ~~r981~~ | ~~A trigger not about itself that acts on "this" (+1/+1 counters, untap, animate, grant) still affects a new object after the source blinked (rule 400.7); the guard is read only by Pump and BecomesAspect | `Resolver.Objects` `case Self` returns nothing once the source has left; activated abilities record the source's zone-change count~~ | done r991 (triggers; activated abilities still don't record the count) |
| ~~184~~ | ~~r926~~ | ~~The bot keeps its last land for a graveyard card only for plain-mana flashback; unearth, disturb, escape, embalm, retrace, scavenge and jump-start are missed~~ | done r990 |
| ~~65~~ | ~~r946~~ | ~~Token ability text: only Treasure, Food and Clue are noted; Blood, Lander, Mutagen, Gold and Shard show effect kinds~~ | done r992 |
| ~~59~~ | ~~r920~~ | ~~An activated ability under a flavor word gets no printed text~~ | done r994 |
| ~~52~~ | ~~r963/968~~ | ~~Override lines skip the InterveningIf pass, so their triggers have no `If`; 11 of them are `Sequence[Conditional, …]`, which `Game.InterveningIf` also rejects~~ | done r994 (InterveningIf on override lines; TokenAbilities on overrides still open) |
| ~~37~~ | ~~r936~~ | ~~The Skirk Prospector stop only knows sacrifice-another costs; tap-another, discard, mill and exile mana costs still auto-pass~~ | done r995 (tap, untap, exile, discard and mill costs) |
| ~~37~~ | ~~r982~~ | ~~As-enters choices other than single card name, color or creature type (opponent, basic land type, odd/even, card type, number) run after entry~~ | done r996 (every value choice; a choice of an object is still made once it's there) |
| ~~23~~ | ~~r902~~ | ~~`Restraint.Pointless` lets the bot pay life for mana that just empties ("{T}, pay 1 life: add …")~~ | done r990 |
| ~~22~~ | ~~r929~~ | ~~"Sacrifice it unless you pay …" on entering: `ArrivesToDie` only handles paying total power~~ | done r998 (sacrifice, return, exile, tap and discard fodder) |
| ~27 | r918/944/946/947/963/965/971 | (r1006 re-probe with `spending: true`: Gemstone Mine and the depletion lands already pay; "{t}, tap an untapped creature you control" (Springleaf Drum and 7 more) now pays; "tap N untapped [creatures]" without {t} (Heritage Druid, Birchlore Rangers, Seton) pays since r1007; mana-restricted and condition-gated sources are by design) Mana sources auto-pay misses (counter removal for a single color, "for each" filters, depletion lands, any-color sacrifice, pay-life without a tap, Gilded Goose-like costs) | one general branch in `ManaPayment.CostlySources`/`FilterSources`/`Sources` |
| ~~10~~ | ~~r963/968~~ | ~~`InterveningIf.Lift` doesn't unwrap FlavorAbility~~ | done r994 |
| ~~8~~ | ~~r899~~ | ~~Picks from exile are taken silently (first N)~~ | done r997 |
| ~~7~~ | ~~r900~~ | ~~The bot may sacrifice a damage sweeper that hits nothing of theirs~~ | done r997 |
| ~~7~~ | ~~r931~~ | ~~"Can't be blocked except by three or more" offers a lone blocker, then drops it~~ | done r999 (`Game.FewestBlockers` for the bots' blocks and the blockers prompt) |
| ~~7~~ | ~~r970/975~~ | ~~Token quoted abilities wrapped in a SpellAbility, or under a sorcery-speed grant, keep a spell ability on the token~~ | done r999 (`Own()` makes a granted spell ability a static and unwraps a spell-read keyword-and-grant sequence) |
| 7 | ovr 647/651 | "It"/"its" in a trigger bound to Self after "choose target card", "turn face up", and characteristic reads (Augury Adept, Djinn of Wishes, Night Nurse, Salvager of Ruin, Summoner's Egg) | `SelfReferenceRepair.cs` |
| 6 | ovr 648 | A sentence after an ability on an instant or sorcery becomes its own SpellAbility (Geistblast, Visionary's Dance, Seize the Soul, Show of Confidence, Photon Blast Barrage, Lumaret's Favor) | `Lowerer.cs:269` / the `CorpusLowering` merge also joins SpellAbility |
| ~~6~~ | ~~r904~~ | ~~Reflexive "when you do" damage or tap at a creature isn't checked for an own-only target~~ | done r1005 (General Traag, Savai Thundermane, Thousand Moons Crackshot, Hypothesizzle) |
| ~~6~~ | ~~r925~~ | ~~Life-payment prompts in `LifeForMana.cs:70` and `CombatTaxes.cs:154` don't set `LifeCost`~~ | done r997 |
| ~~6~~ | ~~r988~~ | ~~"If it was a …" lowered tenseless (Weatherseed Totem, Old-Growth Troll, Avacyn's Collar, Slayer's Plate, Overgrowth Elemental, Taborax)~~ | done r998 (`PastTenseKind`, 15 cards) |
| 4 | ovr 661 | "Target A, B, or nonbasic C" lowered as C filtered by "A or B or nonbasic" (Befoul, Ray of Ruin, Radiant Strike, Satsuki; old override 148 too) | `Rules.Selectors.cs` `ManyOf<G.TargetQualifier>` |
| 4 | r979 | "From a single graveyard" lacks the same-owner predicate outside targets | lowering at the graveyard phrase |
| ~~3~~ | ~~r898~~ | ~~"You may pay {X}{R}" pays X = 0 (Flameblast Dragon, Tilonalli's Summoner, Azor)~~ | done r1001 |
| ~~1~~ | ~~b1000~~ | ~~Delve exiles cards from the graveyard automatically, with no choice of which (Temporal Trespass)~~ | done r1008 (the player chooses, the payment's own picks offered first and taken by the bots) |
| ~~?~~ | ~~b1003~~ | ~~Automatic payment taps creature-lands (Den of the Bugbear, Hive of the Eye Tyrant) for generic mana ahead of plain lands~~ | not reproduced (r1005): payment already taps a land that can animate last; with Swamp, Mountain, Den and Hive, {1}, {2}, {1}{B}, {1}{R} all leave both creature-lands untapped, so the game's colors likely needed them |
| ~~1~~ | ~~b1003~~ | ~~After a service restart, a resumed playtest match answers "No match" to the duel tool (d1bcb00b74 was cut short; the publish ran while it played)~~ | done r1011: "No match" was only the restart's gap, but a resumed playtest showed the whole game (the bot's hand and library by name); the playtest seat is now kept with the match and restored |
| ~25 | r1002 probe | (r1004: riders "you gain life" and "put a counter on this", and mana "equal to" a count, now pay; "any color a land an opponent controls could produce" was the probe's own empty opponent board; left: Leafkin Avenger's "for each") Tap-for-mana sources `Plan` can't pay with (a 2026-12-19 probe put each corpus mana ability on a stocked board and paid {6}): mana by a count ("equal to this creature's power", devotion: Viridian Joiner, Karametra's Acolyte, Leafkin Avenger), mana with a rider (Pristine Talisman, The Great Henge, depletion counters on Land Cap and Lava Tubes, Twitching Doll's nest counter), "any color a land an opponent controls could produce" (Exotic Orchard, Fellwar Stone) | `ManaPayment.Sources`, with the ~35 row above |
| ~~33~~ | ~~b1001~~ | ~~The bot casts Stonecloaker over and over, returning itself to hand~~ | done r1003 (`Restraint.ReturnsOnlyItself`) |
| 2 | ovr 655/657/658 | "Whenever … this turn" not lowered as a trigger lasting the turn (The Clone Saga III, Zombie Boa; Glimpse of Nature's cast trigger done in the engine r998) | a lowering rule, retiring 16 overridden lines |
| ~~2~~ | ~~r948~~ | ~~Bot targeting compares card types only against subtypes (Nyx Infusion, Armament of Nyx)~~ | done r1005 |
| ~~2~~ | ~~r926~~ | ~~Buffs with no duration (Blue Dragon, Aurelia)~~ | done r1009 (a duration said once at the front of a sequence carries to the buffs after it) |
| ~~2~~ | ~~r898~~ | ~~"May discard up to" asks yes/no, then how many~~ | done r997 |
| ~~3~~ | ~~r998~~ | ~~Emblems aren't shown on the board nor their creation logged, and an emblem's trigger has empty stack text (Jace, Unraveler of Secrets)~~ | done r1009 (named for their source, their quoted text noted at load, logged, and listed in the player panel) |
| ~~1~~ | ~~b1008~~ | ~~Declaring blockers doesn't say a block tax applies (Archangel of Tithes) nor which blocker is kept when not all can be paid for~~ | done r1010 for the tax prompt (names its source, the creatures paid for and those left out); the blockers prompt itself still doesn't mention the tax |
| ~~1+~~ | ~~r998~~ | ~~A token's quoted mana ability labelled "sacrifice: AddMana" (Eldrazi Scion from Eldrazi Skyspawner)~~ | done r1007 (Interpreter.Describe puts a granted AddMana in words; Goldspan Dragon's Treasures too) |
| ~~1~~ | ~~b1007~~ | ~~A Hullbreaker Horror trigger's stack line read "targeting #122" without a name once its token target had left~~ | done r1011 (the target's last known name, marked gone) |
| ~~1~~ | ~~b1011~~ | ~~Nahiri, the Harbinger's -2 prompt reads "Choose an enchantment tapped permanent to exile" (an "or" of an enchantment and a tapped artifact or creature, worded as one) ~~ | done r1014 (each kind the target may be, worded) |
| ~~1~~ | ~~b1010~~ | ~~Smokebraider's Elemental-only mana went unused while four lands paid for Soul Snuffers (restricted mana that qualifies could be spent first)~~ | done r1013 (qualifying restricted mana is spent first) |
| 1 | b1006 | Hollow One's {3} paid with Savannah and two of Black Lotus's three mana (not reproduced on a bare board: Lotus alone pays; the game's cost reduction may matter) | `ManaPayment` spare-mana pass |
| ~~1~~ | ~~r999~~ | ~~Runeforge Champion's search shuffles twice and moves the found card hand to hand~~ | done r1008 (a move of "those" after a bare search is its placement, a shuffle after it its ending: Bribery, Acquire, Tithe and 64 more) |
| singles | various | Chain Stasis (copy costs mana), Faithful Mending (three-step loot), Kozilek's X discard, Soul Burn (lowering cap), Sheoldred's Restoration ("otherwise … that much"), Bring the Ending, Outmuscle, Necromancy override 458, Mycosynth Gardens `MaxX`, Collective Effort escalate, Glimpse of Nature trigger kind | see `scratch/sweep/*.md` |

## Done

- r1014: a face-down exile "you can't look at" is known to no one (Bomat Courier, Connecting the Dots), an equipment moved to another permanent "becomes unattached" from the first (Captain's Hook), an edict at opponents with nothing to sacrifice isn't cast (Vona's Hunger; Cruel Edict, Clip Wings, Run Afoul and 5 more), and a target of several kinds is worded as each (Nahiri, the Harbinger's -2).

- r1013: an optional "sacrifice three …" can't be done in part (Scavenger's Talent; Leviathan, Prowling Pangolin, Giant Opportunity, Rakdos, Patron of Chaos), and restricted mana a spell may spend is spent first (Smokebraider), unless that taps a creature for a single mana.

- r1012: "it" after a card is put onto the battlefield is the permanent (Nahiri, the Harbinger's -8 gave no haste and never returned the card; 35 cards share the shape, Zirilan of the Claw, Impromptu Raid, Treacherous Urge among them), a granted "you may cast this card from exile" is a permission (Lukka, Coppercoat Outcast; Kethis, Monk Class, Wrenn and Realmbreaker, Case of the Uneaten Feast), and "whenever you play a land from exile" triggers (Pia Nalaar, Consul of Revival; Rocco, Gwen Stacy).

- r1011: a resumed playtest match is played fairly (its playtest seat kept with the match; after a restart the duel tool showed the bot's hand and library), and a stack target gone from the game keeps its name.

- r1010 (checkpoint, against r1000: verify and the frugal castcheck identical, castcheck the same but a timing line; abilitycheck's changes are Lavinia and Roiling Vortex no longer triggering on paid spells, Ivory Tower gaining no negative life, and Sundering Titan off a list): a base power set until end of turn ends with the turn (Arni Brokenbrow, Sita Varma) and the bots don't boast it lower; a library-to-graveyard move that isn't a mill is logged (Mind Funeral); declining "you may … Otherwise, …" takes the otherwise (Matter Reshaper, Aid from the Cowl, Bre of Clan Stoutarm, Fecund Greenshell); a combat tax names what it pays for; the round 1007 land check on "you may cast that card" looks only at cards already named (Buster Sword's hand pick was taken without a choice).

- r1009: a duration said once at the front of a sequence holds for the buffs after it (Blue Dragon, Aurelia, Exemplar of Justice); emblems are named for their source, keep their quoted text, are logged when got, show in the player panel, and name their triggers on the stack (Jace, Unraveler of Secrets).

- r1008: a move of "those" after a bare search is its placement (Runeforge Champion shuffled twice; Bribery, Acquire, Tithe and 64 more); delve asks which cards to exile; a card put into a graveyard from a hand or the stack triggers its own "from anywhere" (Emrakul, the Aeons Torn discarded); "+3/-3" is harm to the bots (Spatial Contortion and 15 more); a negative life amount is none (Marionette Master at -1/1, gain and loss both); "for each player, choose … in that player's graveyard" passes over each player (Breach the Multiverse, Sepulchral Primordial); a creature land's X is paid without tapping itself (Lair of the Hydra).

- r1007: Heritage Druid and Birchlore Rangers pay by tapping creatures; costly and creature sources come before snow (a Treasure was sacrificed for Negate beside snow Islands), and Diversify never swaps a creature in (Wind Zendikon's Forest); a land exiled by "you may cast that card. If you don't, …" isn't offered and the "if you don't" holds (Chandra, Torch of Defiance); "no mana was spent" is none at all, a free spell included (Lavinia, Roiling Vortex, Nix, Freestrider Commando); granted mana abilities and crew are named in words; the playtest tool refuses index= on a picks decision.

- r1006: Springleaf Drum-style "tap an untapped creature" mana; the owner orders cards put onto a library with no order given (Lim-Dûl's Vault, 105 destinations); Thoughtseize-style "that player discards" with a life cost isn't cast at an empty hand; an equipment's "attach it to target creature you control" helps, and in combat any bot favors an attacker or blocker for a help effect (Embercleave); run-together target kinds read in words (Stifle).

- r1005: a "permanent … put into a graveyard" trigger needs the battlefield (Aetherworks Marvel, Patron of the Nezumi, Prince of Thralls); a target its own condition spares is neither aimed at nor cast at (Fatal Push and 27 more: Burnout, Ghastly Demise, Hydroblast, Pyroblast, Prohibit…); a self-sacrifice for a shrink that kills nothing is held (Bloodtithe Harvester); a reflexive "choose up to that many" offers its modes (Tranquil Frillback, Hawkeye, Cemetery Desecrator, Hylda of the Icy Crown); payment taps any creature after the lands (Enduring Vitality's grant); log lines carry their own turn; plus the r904 and r948 rows above.

- r1004: mana sources with a harmless rider or a counted amount pay (Pristine Talisman, Land Cap, Viridian Joiner); equip targets another creature, and an equipment that's become a creature unattaches (Ghostfire Blade with Ensoul Artifact).

- r1003: the bots finish a payment through its mana window (Summoner's Pact with Heritage Druid); the search prunes a spell with no target worth it, read as cast (cleaved Parasitic Grasp) and target intent reads cleaved text; `Wasted` skips the engine's `ModalEffect` (Boros Charm was judged by one mode); "target player creates a token" is help (Prismari Command); "choose a land of each basic land type" picks one of each (Sundering Titan); a "{t}, pay {e}" mana source counts (Servant of the Conduit); a creature whose enters bounce finds only itself isn't cast (Stonecloaker and 32 more).

- r1002: the search bot doesn't hold a ritual for later under HoldInstants (Dark Ritual into Animate Dead); a choice's question is in words ("Choose odd or even", Extinction Event).

- r1001: an undefined X in "you may pay {X}{R}" is chosen by the payer and carries to the rest of the ability (Flameblast Dragon, Tilonalli's Summoner, Azor; a bare {X} was already asked as how much).

- r1000: `SacrificesForLife` covers "sacrifice this" (Darkheart Sliver); the optional prompt names a face-up exiled card. Checkpoint clean against r990.

- r999: `Game.FewestBlockers` (menace, "except by N or more", "unless all … block it") for `CombatPlans` and the blockers prompt; token spell-ability grants unwrapped in `Own()`; ChangeZone sets "that many"; AnyCombination mana counted in payment; converge-aware `Diversify`; `Restraint.ExpiresUnused`.

- r998: `ArrivesToDie` reads sacrifice, return, exile, tap and discard fodder (Coral Atoll, 22); `PastTenseKind` (15 cards); `SharedSubject` takes a shuffling subject and a "for each" draw (Unmoored Ego, Lost Legacy, Deadly Cover-Up, The Stone Brain, The End, Test of Talents); "exiled from their hand this way" by origin zone; mana riders' "can't be countered" (Cavern of Souls) no longer a blanket rule; color indicators for costless cards (11).

- r997: counted picks from exile are the player's (Blight Herder); damage sweepers in `Pointless` (Bloodfire Dwarf); `LifeCost` on the Defiler and combat-tax life prompts; "may discard up to" asks only how many (Fable of the Mirror-Breaker).
- r996: every as-enters choice of a value is made before entry (Thran Portal); `SharedSubject` gives a coordinated later verb its subject (Vendilion Clique and 16 more); keyword costs offered for cards cast by permission (spectacle from exile).
- r995: `Stops.ManaOnlyByHand` covers every cost payment never spends (Birchlore Rangers); a payment during resolution that automatic payment can't make offers the payer their mana abilities first (605.3a; Summoner's Pact with Heritage Druid, and any "unless … pays").
- r994: flavor-word activated abilities read as their line (recursive `Unlabeled`); `InterveningIf.Restore` runs on override lines and lifts under flavor words (62 cards, Ana Sanctuary and the Sanctuary cycle, Colfenor's Urn, Spider-Man 2099 …).
- r993: `DamageSourceIt` lowers "it deals N damage instead" with the card as the source (14 cards); `BoundStatics` also joins an unbound "those creatures" after a targeting ability (Saiba Trespassers).
- r992: `PredefinedTokens` registers each activated ability's reminder text (Blood, Lander, Mutagen, Gold, Shard, Map, Heartwood, Mutavault).
- r991: `Resolver.Objects` `Self` is empty for a source that blinked before its trigger resolved (confirmed with Skyknight Squire); damage it deals still comes from it.
- r990: `HoldLastLand` reads every graveyard keyword's cost (and retrace-style casts at the card's own cost, and graveyard abilities' mana); `Pointless` stops standalone pay-life mana (Mana Confluence and the like).
- r989: "search for an X card or a Y card" lowered as one union (8 cards; override 663's Armadillo line retired).
