namespace MTGRulesIR.Model;

/// <summary>Something that happens to the game, one-shot or continuous: the payload of every ability frame.</summary>
public abstract record Effect : IrNode;

public sealed record OpaqueEffect(string Text, string Glyph) : Effect, IOpaque;

/// <summary>Effects done in order.</summary>
public sealed record Sequence(IReadOnlyList<Effect> Steps) : Effect;

/// <summary>An effect done only if a condition holds. <paramref name="Closing"/>: the "if" closes a trigger's sentence ("…, draw a card if you control a Demon"), and so is no intervening one (603.4).</summary>
public sealed record Conditional(Condition If, Effect Then, Effect Else = null, bool? Closing = null) : Effect;

/// <summary>
/// An effect done by the players named, where the effect itself has no place for who does it: "target opponent puts a
/// card from their hand on top of their library", "defending player exiles two permanents they control", "each player
/// returns a creature they control to its owner's hand". Each such player does it in turn: the choices in it are
/// theirs, and "they" and "their" in it are that player.
/// </summary>
public sealed record PlayerDoes(Selector Player, Effect Effect) : Effect;

/// <summary>An effect a player may choose to do ("you may draw a card").</summary>
public sealed record Optional(Effect Effect, Selector Chooser = null) : Effect;

/// <summary>An effect put off to a later point in the turn ("destroy it at the beginning of the next end step").</summary>
public sealed record Delayed(Event When, Effect Effect) : Effect
{
    /// <summary>Whether what it targets is chosen as it triggers, and not with the targets of what sets it up: "at the beginning of the next combat phase this turn, target creature …".</summary>
    public bool? TargetsThen { get; init; }
}

/// <summary>Drawing cards; as a trigger's event, <see cref="Filter"/> is what the drawn card must be ("draws a card with the chosen name"), and <see cref="ExceptFirstDraw"/> leaves out the first card drawn in each draw step ("except the first one they draw in each of their draw steps").</summary>
public sealed record Draw(Selector Player, Quantity Count, bool UpTo = false, bool Additional = false, ObjectFilter Filter = null, bool? ExceptFirstDraw = null) : Effect;

public sealed record Discard(Selector Player, Quantity Count, ObjectFilter Filter = null, bool AtRandom = false, bool UpTo = false) : Effect;

/// <summary>A source dealing damage, to one recipient or several, perhaps divided among them as the controller chooses, perhaps of a kind (combat, noncombat).</summary>
public sealed record DealDamage(Selector Source, IReadOnlyList<DamagePortion> Portions, string Divided = null, string Kind = null) : Effect;

/// <summary>A creature fighting another, or creatures fighting each other.</summary>
public sealed record Fight(Selector Fighter, Selector Opponent = null, bool EachOther = false) : Effect;

/// <summary>Spells that creatures tapped while casting help pay for: convoke, as an effect on other spells.</summary>
public sealed record Convoke(Selector Spells) : Effect;

/// <summary>Cards shuffled into a library.</summary>
public sealed record ShuffleInto(Selector Cards, ZoneRef Library) : Effect;

/// <summary>A player winning or losing the game, or being unable to: "you lose the game", "you can't lose the game this turn".</summary>
public sealed record GameOutcome(Selector Player, string Result, bool Cant = false, bool ThisTurn = false, bool ForZeroLife = false) : Effect;

/// <summary>Objects becoming, or entering as, a copy of another, with the exceptions the text makes.</summary>
public sealed record BecomeCopy(Selector Objects, Selector Of, string Verb, Duration Duration = null, IReadOnlyList<Effect> Exceptions = null) : Effect;

/// <summary>What creatures may block beyond the usual: only some creatures, an additional creature, any number.</summary>
public sealed record CanBlock(Selector Objects, Selector Only = null, string Count = null, string Period = null) : Effect;

/// <summary>A player barred from playing or casting: "can't cast spells", "can't cast more than one spell each turn", "can't play lands or activate abilities".</summary>
public sealed record CantPlay(Selector Player, string Verb, Selector What = null, Quantity MoreThan = null, Selector OrActivate = null, Duration Duration = null) : Effect;

/// <summary>A player getting an emblem with an ability.</summary>
/// <summary>An emblem with an ability; with a Duration ("until end of turn, any time you could activate a mana ability, you may pay 1 life …"), one that lasts that long.</summary>
public sealed record CreateEmblem(Selector Player, Ability Ability, Duration Duration = null) : Effect;

/// <param name="Ignored">"Flip two coins and ignore one": how many more coins are flipped, the flipper keeping the one they like.</param>
/// <param name="Count">"Flip five coins": how many coins, each a flip of its own; the flips won ("the coins that came up heads") are the amount the next step reads.</param>
public sealed record FlipCoin(Selector Player, int Ignored = 0, bool UntilLost = false, Quantity Count = null) : Effect;

/// <summary>
/// "Flip a coin. If you win the flip, you gain 1 life and target opponent loses 1 life, and you decide whether to flip again. If you lose
/// the flip, you lose 1 life and that opponent gains 1 life, and that player decides whether to flip again. Double the life stakes with
/// each flip." Rounds of flips for doubling stakes against Opponent, each round's winner deciding whether there's another.
/// </summary>
public sealed record FlipCoinForStakes(Selector Opponent, int Stake = 1) : Effect;

/// <summary>
/// Two creatures in combat trade their blocks. Blockers ("if each of those creatures could block all creatures that the other is
/// blocking, remove both of them from combat. each one then blocks all creatures the other was blocking"), or, with Attackers, two blocked
/// attackers ("if each could be blocked by all creatures that the other is blocked by, each creature that's blocking exactly one of those
/// attacking creatures stops blocking it and is blocking the other").
/// </summary>
public sealed record SwapBlocks(Selector Objects, bool Attackers = false) : Effect;

/// <summary>Spells castable as though they had flash, perhaps for a period, perhaps for more mana.</summary>
/// <remarks><see cref="ExtraCost"/>: "if you behold a dragon as an additional cost to cast it".</remarks>
public sealed record CastAsThoughFlash(Selector Spells, Duration Duration = null, PayMana Extra = null, Cost ExtraCost = null) : Effect;

/// <summary>Permanents their controller may choose not to untap during a step.</summary>
public sealed record MayNotUntap(Selector Objects, PhaseRef Step) : Effect;

/// <summary>Abilities that can't be activated, perhaps excepting mana abilities; for a time, where a spell or ability says so for one ("until your next turn").</summary>
public sealed record CantBeActivated(Selector Abilities, bool ExceptMana = false, bool TapCostOnly = false, Duration Duration = null) : Effect;

/// <summary>Objects phasing out or in.</summary>
public sealed record Phasing(Selector Objects, string Direction, Duration Duration = null) : Effect;

/// <summary>"Tap that creature as it phases in this way" (Oubliette): what has phased out comes back tapped.</summary>
public sealed record PhasesInTapped(Selector Objects) : Effect;

/// <summary>
/// Objects that can't phase in, or can't phase out, for a while: "until your next upkeep, target permanent can't phase
/// out", "it can't phase in for as long as you control this saga". <paramref name="Direction"/> is "In" or "Out".
/// </summary>
public sealed record CantPhase(Selector Objects, string Direction, Duration Duration = null) : Effect;

/// <summary>
/// Meld: "if you both own and control this and a creature named bruna, the fading light, exile them, then meld them into
/// brisela, voice of nightmares". <paramref name="Partner"/> is the other half (a permanent you both own and control, by
/// name); <paramref name="Into"/> the melded face's name. This and the partner are exiled, then put onto the battlefield
/// as one permanent.
/// </summary>
public sealed record Meld(Selector Partner, string Into, IReadOnlyList<string> States = null) : Effect;

/// <summary>Counters moved from one object to another.</summary>
/// <remarks><paramref name="Copy"/>: "put the same number of each kind of counter on that creature", taking none away.</remarks>
public sealed record MoveCounters(CounterSpec Counters, Selector From, Selector To, bool Copy = false) : Effect;

/// <summary>Counters distributed among objects as the controller chooses.</summary>
public sealed record DistributeCounters(CounterSpec Counters, Selector Among, string Range, bool Targeted = false) : Effect;

/// <summary>The counters of a kind on an object doubled.</summary>
public sealed record DoubleCounters(string Kind, Selector On, bool EachKind = false) : Effect;

/// <summary>Doing the preceding process again: once, any number of times, once for each of some things.</summary>
public sealed record Repeat(Quantity Times = null, Selector ForEach = null) : Effect;

/// <summary>An additional phase added to the turn: "after this main phase, there is an additional combat phase followed by an additional main phase".</summary>
public sealed record AdditionalPhase(string Phase, string Anchor = null, string Count = null, bool After = false, bool FollowedByMainPhase = false) : Effect;

/// <summary>A player having no maximum hand size.</summary>
public sealed record NoMaximumHandSize(Selector Player, Duration Duration = null) : Effect;

/// <summary>
/// The legend rule not applying: to everything (no <paramref name="Objects"/>), or to some permanents ("permanents
/// you control"), or to them only while there are exactly <paramref name="Exactly"/> of them.
/// </summary>
public sealed record LegendRuleOff(Selector Objects = null, int? Exactly = null) : Effect;

/// <summary>"You may look at an additional two cards each time you surveil": a keyword action its controller takes is for that many more.</summary>
public sealed record KeywordActionBonus(string Action, Quantity Extra) : Effect;

/// <summary>
/// "You choose which creatures block this combat and how those creatures block", "the attacking player chooses how each creature
/// blocks each combat": <paramref name="Chooser"/> declares the defending player's blocks. A static (no duration) holds each
/// combat; as an effect, it holds for this turn's combats.
/// </summary>
public sealed record ChooseBlocks(Selector Chooser, Duration Duration = null) : Effect;

/// <summary>"You choose which creatures attack this turn": <paramref name="Chooser"/> declares the active player's attackers this turn.</summary>
public sealed record ChooseAttacks(Selector Chooser, Duration Duration = null) : Effect;

/// <summary>Creatures that must block an attacker if able.</summary>
public sealed record MustBlock(Selector Blockers, Selector Attacker, Duration Duration = null) : Effect;

/// <summary>Objects losing all abilities; <paramref name="Except"/> names what they keep ("ManaAbilities": "all lands lose all abilities except mana abilities").</summary>
public sealed record LoseAllAbilities(Selector Objects, string Except = null) : Effect;

/// <summary>Objects losing the one ability quoted ("this creature loses 'prevent all damage that would be dealt to this creature'"), and nothing else.</summary>
public sealed record LoseAbility(Selector Objects, Ability Ability) : Effect;

/// <summary>A spell that was exiled from the stack put back onto it by its controller as a copy of what it was: its targets, x and choices kept, and not cast ("the player puts it onto the stack as a copy of the original spell").</summary>
public sealed record PutBackOntoStack(Selector Card) : Effect;

/// <summary>Damage dealt to one recipient: the amount (null for damage of no stated amount, as a replacement's condition speaks of it) and, when the portion says so, its kind (combat, noncombat).</summary>
public sealed record DamagePortion(Quantity Amount, Selector To, string Kind = null) : IrNode;

public sealed record GainLife(Selector Player, Quantity Amount) : Effect;

public sealed record LoseLife(Selector Player, Quantity Amount) : Effect;

public sealed record Destroy(Selector Objects, string Manner = null) : Effect;

public sealed record Exile(Selector Objects, Duration Until = null, CounterSpec WithCounters = null, string Manner = null) : Effect;

/// <summary>
/// Objects getting, having or losing buffs: a power/toughness change, keywords, or both ("gets +1/+1 and has flying
/// until end of turn"), or base power and toughness set outright ("has base power and toughness 4/4").
/// </summary>
public sealed record Pump(Selector Objects, Quantity Power = null, Quantity Toughness = null, IReadOnlyList<KeywordInstance> Keywords = null, StatsMod BaseStats = null, Duration Duration = null, bool Remove = false, Quantity PerEach = null, IReadOnlyList<KeywordInstance> ChoiceOf = null) : Effect;

/// <summary>Objects tapped - or, with <paramref name="During"/>, a standing rule to tap them at a step: "tap all creatures you control during each opponent's untap step".</summary>
public sealed record Tap(Selector Objects, Duration During = null) : Effect;

/// <summary>"Target unblocked attacking creature becomes blocked": blocked with nothing blocking it.</summary>
public sealed record BecomeBlocked(Selector Objects) : Effect;

/// <summary>Objects untapped - or, with <paramref name="During"/>, a standing rule to untap them at a step: "untap all permanents you control during each other player's untap step".</summary>
public sealed record Untap(Selector Objects, Duration During = null) : Effect;

public sealed record TapOrUntap(Selector Objects, Duration During = null) : Effect;

/// <summary>"As this permanent transforms into Curse of Leeches, attach it to a player."</summary>
public sealed record AttachToPlayerAsTransforms() : Effect;
/// <summary>
/// What a permanent played or cast under this one's "once during each of your turns, you may play …" gains: "if you do, it gains 'if this
/// permanent would leave the battlefield, exile it instead of putting it anywhere else'". It keeps it, whatever becomes of this one.
/// </summary>
public sealed record PlayedThisWayGains(Ability Ability) : Effect;
/// <summary>"For each {b} in a cost, you may pay 2 life rather than pay that mana."</summary>
public sealed record PayLifeForMana(string Color) : Effect;
/// <summary>"You can't spend mana to cast this spell": only what pays for mana otherwise (convoke, delve).</summary>
public sealed record NoManaToCast() : Effect;
/// <summary>What a card is everywhere but on the battlefield: "as long as Grist isn't on the battlefield, it's a 1/1 insect creature in addition to its other types".</summary>
public sealed record WhileElsewhere(Effect Effect) : Effect;
/// <summary>"You may exile that spell instead of putting it into its owner's graveyard as it resolves": exiled then with this effect's source.</summary>
public sealed record ExileAsItResolves(Selector Spell) : Effect;
/// <summary>"As this creature transforms into Olag, it becomes a copy of …": done as the permanent turns to the face that has it.</summary>
public sealed record AsThisTransforms(Effect Effect) : Effect;
/// <summary>"Casualty x. the copy isn't legendary and has starting loyalty x": what the copy casualty makes of this spell is, beside a copy.</summary>
public sealed record CasualtyCopy(bool NotLegendary = false, Quantity StartingLoyalty = null) : Effect;
/// <summary>"For that player to ignore this effect until end of turn": the player doing it isn't bound by this permanent's restrictions this turn.</summary>
public sealed record IgnoreThisEffect() : Effect;
/// <summary>"Exile any number of black cards from your graveyard with fifteen or more black mana symbols among their mana costs": a cost like collecting evidence, of what Filter names, counting Measure.</summary>
/// <summary>"Restart the game, leaving in exile all non-aura permanent cards exiled with karn": every card goes back to its owner's library and a new game begins, but for what LeaveInExile names, which stays in exile (what the step after reads).</summary>
/// <summary>"Reselect its target at random. (Select from among all legal targets.)": the triggering spell or ability's one target chosen again at random, the one it had among the choices.</summary>
public sealed record ReselectTargetAtRandom(Selector Spells = null, bool? NotYouOrYours = null) : Effect;
/// <summary>"Each player reveals the top card of their library. the player who reveals the card with the greatest mana value may change the target or targets. if two or more cards are tied for greatest, the target or targets remain unchanged": of the triggering spell or ability.</summary>
public sealed record RevealContestChangesTargets() : Effect;
/// <summary>"Note the number and kind of counters that were on that creature": recorded on the source, for ReturnExiledWithNotedCounters.</summary>
public sealed record NoteCounters(Selector Objects) : Effect;
/// <summary>
/// "Return that exiled card to the battlefield under its owner's control tapped with the noted number and kind of counters on it. If you do,
/// return the other exiled cards to the battlefield under their owner's control attached to that permanent": the creature cards exiled
/// with the source, then the rest exiled with it, attached to the creature.
/// </summary>
public sealed record ReturnExiledWithNotedCounters() : Effect;
/// <summary>"Note the type and amount of mana spent to pay this activation cost": recorded on the source, for AddNotedMana.</summary>
public sealed record NoteManaSpent() : Effect;
/// <summary>"While you're searching your library, you may cast this card from your library": a static of the card, read as its owner searches (Game.CastWhileSearching).</summary>
public sealed record CastWhileSearchingLibrary() : Effect;
/// <summary>"All instances of color words in the text of spells and permanents are changed to the chosen color word": a static of the source, its chosen "Color" (Game.ApplyStandingTextChanges).</summary>
public sealed record ColorWordsBecomeChosen() : Effect;
/// <summary>
/// "You may choose a creature card in your hand whose mana cost could be paid by some amount of, or all of, the mana you spent on {x}. If
/// you do, you may cast that card face down as a 2/2 creature spell without paying its mana cost", with its rider: the creature it becomes,
/// not yet turned face up, is turned face up instead as it would assign or deal damage, be dealt damage, or become tapped (Game.Masked).
/// </summary>
public sealed record CastFaceDownWithinManaSpent() : Effect;
/// <summary>
/// "You control that player until {this} finishes resolving. The player plays that card if able. While doing so, the player can activate
/// mana abilities only if they're from lands that player controls … If the chosen card is cast as a spell, you control the player while
/// that spell is resolving" (Game.CommandPlay).
/// </summary>
public sealed record CommandPlay(Selector Player, Selector Card) : Effect;
/// <summary>
/// "This turn, instead of declaring blockers, each defending player chooses any number of creatures they control and divides them into a
/// number of piles equal to the number of attacking creatures … assign each pile to a different one of those attacking creatures at random.
/// Each creature in a pile that can block the creature that pile is assigned to does so" (Game.PileBlocks).
/// </summary>
public sealed record BlockByRandomPiles() : Effect;
/// <summary>"Add this artifact's last noted type and amount of mana": a mana ability's effect (what NoteManaSpent recorded).</summary>
public sealed record AddNotedMana() : Effect;
public sealed record RestartGame(Selector LeaveInExile = null) : Effect;
public sealed record ExileFromGraveyardTotaling(int Total, ObjectFilter Filter = null, string Measure = null) : Effect;

/// <summary>"Secretly choose a number between 1 and 5 that hasn't been chosen. If you do, an opponent guesses which number you chose, then you reveal it": then what follows a wrong guess (that much the number guessed) or a right one.</summary>
public sealed record GuessTheNumber(int Min, int Max, Effect Wrong, Effect Right) : Effect;

/// <summary>
/// "Exchange the text boxes of those creatures": each has the other's abilities, and nothing else of it, for as long as the
/// duration says. The two are <paramref name="First"/>'s, or its one and <paramref name="Second"/>'s.
/// </summary>
public sealed record ExchangeTextBoxes(Selector First, Selector Second = null, Duration Duration = null) : Effect;

/// <summary>"Choose a card name that hasn't been chosen from among …. Create a copy of the card with the chosen name. You may cast the copy", for its costs.</summary>
public sealed record CastCopyOfNamedCard(IReadOnlyList<string> Names) : Effect;

/// <summary>
/// "Companion — …" (702.139): what a starting deck must be like for its owner to reveal this card from outside the game as their companion: each card of it that
/// <paramref name="Of"/> names (null: every card) is as <paramref name="Is"/> says (null: nothing is asked), and the deck as a whole as <paramref name="Deck"/> says of those.
/// </summary>
public sealed record Companion(ObjectFilter Of = null, ObjectFilter Is = null, DeckCondition? Deck = null) : Effect;

/// <summary>"As you create your deck, circle two of the colors below" (Cryptic Spires): chosen as the game starts, before any card is drawn.</summary>
public sealed record CirclesColors(int Count) : Effect;

/// <summary>Space sculptor: the battlefield is divided into alpha, beta and gamma sectors, and each creature is assigned to one by its controller, opponents first.</summary>
public sealed record SpaceSculptor : Effect;

/// <summary>"Creatures in each sector can be blocked this turn only by creatures in the same sector."</summary>
public sealed record BlockedOnlyInSector : Effect;

/// <summary>"You control your opponents while they're searching their libraries": you make the choices of their searches.</summary>
public sealed record ControlsOpponentsSearches : Effect;

/// <summary>"While an opponent is searching their library, they exile each card they find. You may play those cards for as long as they remain exiled", with mana of any color.</summary>
public sealed record ExilesWhatOpponentsFind : Effect;

/// <summary>"Exile this haunting target creature for as long as that creature remains on the battlefield": from the battlefield, and back as the creature leaves it.</summary>
public sealed record ExileHaunting(Selector Creature) : Effect;

/// <summary>
/// "Its name is the last chosen name": the objects have the name chosen for the source instead of their own. With
/// <paramref name="AllNonlegendaryCreatures"/>, "has all names of nonlegendary creature cards in addition to its name". With a
/// <paramref name="Name"/>, that one ("named legitimate businessperson").
/// </summary>
public sealed record NameGiven(Selector Objects, bool AllNonlegendaryCreatures = false, string Name = null) : Effect;

/// <summary>
/// "Note a creature type that hasn't been noted for this saga"; with <paramref name="Of"/>, one of that object's own ("note one of its
/// creature types that hasn't been noted for Volo's Journal"). The type noted is also the source's chosen creature type ("of that type").
/// </summary>
public sealed record NoteCreatureType(Selector Of = null) : Effect;

/// <summary>"You may tap lands you don't control for mana. Spend this mana only to cast spells" (Piracy).</summary>
public sealed record TapsOthersLands(Selector Player, Duration Duration = null) : Effect;

/// <summary>"That player guesses whether the card's mana value is greater than 4": they answer yes or no, and whether they were right is
/// what "if the player guessed wrong" reads.</summary>
public sealed record GuessWhether(Selector Player, Condition Statement) : Effect;

/// <summary>"If this enchantment leaves the battlefield, this effect continues until end of turn": its standing rules outlast it until the turn ends.</summary>
public sealed record LingersUntilEndOfTurn() : Effect;

/// <summary>"During your turn, as long as you haven't activated an exhaust ability this turn, you may activate exhaust abilities as though they haven't been activated."</summary>
public sealed record ExhaustAgain(Selector Player) : Effect;

/// <summary>"If you would pay life while your library has at least that many cards in it, exile that many cards from the top of your library instead."</summary>
public sealed record ExilesInsteadOfPayingLife(Selector Player) : Effect;

/// <summary>"As long as this card is in your graveyard, if you would learn, you may instead return this card to the battlefield."</summary>
public sealed record ReturnInsteadOfLearning(Selector Objects) : Effect;

/// <summary>
/// "If your life total would be reduced to 0 or less, instead transform this creature and your life total becomes 3. Then if this
/// creature didn't transform this way, you lose the game."
/// </summary>
public sealed record TransformsInsteadOfDying(Selector Objects, int LifeBecomes) : Effect;

/// <summary>"Simultaneously untaps each tapped … and taps each untapped …": each object's tapped state flips at once.</summary>
public sealed record ToggleTapped(Selector Objects) : Effect;

public sealed record PutCounters(Selector Objects, CounterSpec Counters) : Effect;

public sealed record RemoveCounters(Selector Objects, CounterSpec Counters) : Effect;

/// <summary>Counters of a kind, counted: "three +1/+1 counters", "a doom counter", "two or more charge counters", "exactly three tide counters".</summary>
/// <summary><paramref name="Cap"/> is the most of the kind the object may have after the counters are put ("can't cause the total number of +1/+0 counters on this creature to be greater than four").</summary>
public sealed record CounterSpec(string Kind, Quantity Count, bool Additional = false, string Bound = null, string Prefix = null, Quantity Cap = null) : IrNode;

/// <summary>"This ability can't cause the total number of +1/+0 counters on this creature to be greater than four": said after the counters it limits; the lowering gives the limit to them (<see cref="CounterSpec.Cap"/>).</summary>
public sealed record CounterCap(string Kind, Selector Holder, Quantity Limit) : Effect;

/// <summary>"Players can't untap more than one artifact during their untap steps": of their permanents of the kind, each player untaps at most that many in their untap step.</summary>
public sealed record UntapLimit(ObjectFilter Kind, Quantity Max, Selector Players = null) : Effect;

/// <summary>Creating tokens: the token, how many, and a per-each multiplier.</summary>
/// <summary>Creating tokens. <see cref="Player"/> is who creates them where the text says so ("its controller creates", "target opponent creates"); null is "you".</summary>
public sealed record CreateTokens(Token Token, Quantity Count = null, Quantity PerEach = null, Selector Player = null) : Effect;

/// <summary>What a created token is: described in full (<see cref="TokenSpec"/>), or something the lowering can't yet say (a copy of a permanent, for now).</summary>
public abstract record Token : IrNode;

public sealed record OpaqueToken(string Text, string Glyph) : Token, IOpaque;

/// <summary>A token that is a copy of another object, with the exceptions the text makes ("except it's a 1/1").</summary>
public sealed record TokenCopy(Selector Of, bool Tapped = false, StatsMod Stats = null, IReadOnlyList<Effect> Exceptions = null, bool Attacking = false, Selector Blocking = null) : Token;

/// <summary>The tokens an earlier effect of the card described, made again: "create twelve of those tokens instead".</summary>
public sealed record ThoseTokens : Token;

/// <summary>A token described in full: its types, subtypes, colors, stats, name, keywords, and the abilities it has beyond keywords.
/// <paramref name="Blocking"/> is the attacking creature it enters blocking: "a 1/1 token that's blocking that creature".
/// <paramref name="ManaCost"/> is the one it has when the text gives it ("it's a {4}{b}{b}{b} 7/7 demon creature").</summary>
public sealed record TokenSpec(IReadOnlyList<string> Types = null, IReadOnlyList<string> Subtypes = null, IReadOnlyList<string> Colors = null, Quantity Power = null, Quantity Toughness = null, string Name = null, IReadOnlyList<KeywordInstance> Keywords = null, IReadOnlyList<Ability> Abilities = null, bool Tapped = false, bool Attacking = false, string Predefined = null, Selector AttachedTo = null, bool Legendary = false, bool ChosenColor = false, bool ChosenType = false, Selector Blocking = null, string ManaCost = null, bool? Snow = null) : Token;

public sealed record Sacrifice(Selector Player, Selector Objects) : Effect;

/// <summary>Moving objects to a zone ("return … to its owner's hand", "put … onto the battlefield tapped under your control").</summary>
public sealed record ChangeZone(Selector Objects, ZoneRef To, bool Tapped = false, Selector UnderControlOf = null, IReadOnlyList<string> States = null, IReadOnlyList<Effect> With = null) : Effect;

/// <summary>Adding mana: one option, or a choice among several ("add {b} or {r}").</summary>
public sealed record AddMana(IReadOnlyList<ManaOption> Options, string Amount = null) : Effect;

/// <summary>One way mana can be added: a fixed amount of symbols, or a choice ("one mana of any color").</summary>
public abstract record ManaOption : IrNode;

public sealed record OpaqueManaOption(string Text, string Glyph) : ManaOption, IOpaque;

public sealed record ManaAmount(IReadOnlyList<string> Symbols, Quantity Count = null) : ManaOption;

/// <summary>Objects that can't be the target of some spells or abilities; <paramref name="ByQualifiers"/> narrows them ("aura spells", "abilities from artifact sources").</summary>
public sealed record CantBeTargeted(Selector Objects, IReadOnlyList<string> By = null, Controlled Controller = null, Duration Duration = null, IReadOnlyList<Qualifier> ByQualifiers = null) : Effect;

/// <summary>
/// A combat restriction: what the objects can't do ("attack", "block"), whom it concerns (<paramref name="By"/>: the
/// creatures that can't block them, or that they can't block), the player it concerns ("can't attack you"), modifiers
/// ("alone", "except by"), and a condition under which it holds.
/// </summary>
public sealed record CombatRestriction(Selector Objects, IReadOnlyList<string> Cant, Selector By = null, string Recipient = null, IReadOnlyList<string> Modifiers = null, Condition If = null, Duration Duration = null) : Effect;

/// <summary>Keyword actions done as an effect: "scry 2", "investigate", "bolster 1".</summary>
public sealed record KeywordAction(IReadOnlyList<KeywordInstance> Actions, IReadOnlyList<IrNode> Other = null, Selector Objects = null) : Effect;

/// <summary>A class gaining a level.</summary>
public sealed record GainClassLevel(int Level) : Effect;

/// <summary>Objects staying as they are: tapped, on the battlefield, exiled.</summary>
public sealed record Remains(Selector Objects, string State) : Effect;

/// <summary>A player skipping a step, phase, turn or event: "skip your next untap step", "skip that draw".</summary>
public sealed record Skip(Selector Player = null, PhaseRef Phase = null, string Event = null, Quantity Turns = null) : Effect;

/// <summary>Damage that would be dealt to one thing dealt to another instead.</summary>
public sealed record RedirectDamage(Quantity Amount, Selector From, Selector To, Selector Source = null, bool Combat = false, bool ToAndBy = false, Duration Duration = null) : Effect;

/// <summary>The head of a modal spell or ability: how many modes are chosen, and by whom when not the controller. The modes follow as <see cref="Mode"/> lines.</summary>
public sealed record ChooseModes(string Count, Selector Chooser = null, string Unchosen = null, bool? Repeatable = null, bool? DifferentPlayers = null) : Effect;

/// <summary>"Starting with you, each player votes for time or money": each player in turn, starting with the controller, votes for one of <paramref name="Options"/> ("secretly", all at once, where <paramref name="Secret"/>). The tally is read by <see cref="VoteCount"/> and <see cref="VoteWon"/>.</summary>
/// <param name="Candidates">Where the vote is for objects ("each player votes for a nonland permanent you don't control"): what can be voted for, as the controller sees it. <see cref="MostVoted"/> reads the result.</param>
public sealed record Vote(IReadOnlyList<string> Options, bool Secret = false, Selector Candidates = null) : Effect;

/// <summary>Join forces: "starting with you, each player may pay any amount of mana". Each player in turn order, the controller first, pays as much as they choose; the total is "the total amount of mana paid this way".</summary>
public sealed record EachPlayerPaysAnyMana() : Effect;

/// <summary>"While voting, you may vote an additional time": a static giving its controller one more vote in each vote.</summary>
public sealed record AdditionalVote : Effect;

/// <summary>A choice among effects: riot's "with your choice of a +1/+1 counter or haste".</summary>
/// <param name="Manner">"AtRandom" where no one chooses ("choose one at random"): one of the options whose condition holds, if any.</param>
/// <param name="Chooser">Who chooses when not the controller: "each opponent faces a villainous choice — they lose 5 life, or you draw a card". "They" and "that player" in the options are that player.</param>
public sealed record ChoiceOf(IReadOnlyList<Effect> Options, string Manner = null, Selector Chooser = null) : Effect;

/// <summary>How a permanent enters the battlefield: tapped, with counters, with an ability, under a condition.</summary>
/// <param name="NextTime">"The next time one or more enchantment creatures you control enter this turn, each enters with …": once, not for the whole duration.</param>
public sealed record EntersBattlefield(Selector Objects, IReadOnlyList<string> States = null, IReadOnlyList<Effect> With = null, Condition If = null, Duration Duration = null, bool NextTime = false) : Effect;

/// <summary>Searching zones for cards and putting them somewhere.</summary>
/// <remarks>
/// <see cref="Searcher"/> is whose zones are searched; <see cref="By"/> the player who searches them when that's someone
/// else ("search that player's library": you), null when it's the owner or a target's library searched by you.
/// </remarks>
public sealed record SearchLibrary(Selector Searcher, string Zones, IReadOnlyList<Selector> Wanted, bool Reveal = false, Effect Placement = null, Effect Ending = null, bool Optional = false, Selector By = null) : Effect;

public sealed record Shuffle(Selector Player = null) : Effect;

/// <summary>An effect with a variable defined after it: "…, where x is the number of cards in your hand".</summary>
public sealed record LetVariable(Effect Effect, string Name, Quantity Definition) : Effect;

/// <summary>
/// Paying a cost as an effect: "you may pay {g}", "unless you pay {u}"; <paramref name="Times"/> when it may be paid
/// repeatedly ("pay {1}{g} any number of times"); <paramref name="More"/> a further payment added to it ("plus an
/// additional {1} for each faerie you control"), <paramref name="Plus"/> one not read.
/// </summary>
public sealed record PayCost(Cost Cost, Selector Player = null, Quantity PerEach = null, IrNode Plus = null, Quantity Times = null, PayCost More = null) : Effect;

/// <summary>An effect that happens unless a payment is made; <paramref name="Beforehand"/>: "unless they pay {1} before that step", at any time until the delayed trigger it is the effect of, and not as that resolves.</summary>
public sealed record UnlessPaid(Effect Effect, PayCost Payment, bool? Beforehand = null) : Effect;

/// <summary><paramref name="Divided"/>: the amount is shared out among the recipients, each with a shield of its own.</summary>
/// <summary>"For each kind of counter on target permanent or player, give that permanent or player another counter of that kind."</summary>
/// <summary><paramref name="OrRemove"/>: "put another counter of that kind on it or remove one from it", chosen kind by kind.</summary>
/// <summary><paramref name="Among"/>: the kinds are those among other objects, each put on one of <paramref name="On"/> ("for each kind of counter among creatures you control, put a counter of that kind on either of those tokens").</summary>
public sealed record AddCounterOfEachKind(Selector On, bool OrRemove = false, Selector Among = null, bool? OrPlusOne = null) : Effect;

/// <summary>"That player loses all unspent mana."</summary>
public sealed record LoseUnspentMana(Selector Player) : Effect;

/// <summary>"You don't lose unspent red mana as steps and phases end": mana of <paramref name="Color"/>, or all of it, stays in the pool.</summary>
public sealed record KeepUnspentMana(Selector Player, string Color = null) : Effect;

/// <summary>"That mana becomes colorless" in place of losing it: the unspent mana stays, as mana of <paramref name="Color"/>.</summary>
public sealed record ManaBecomes(string Color) : Effect;

/// <summary>"Can't have counters put on it", "can't have -1/-1 counters put on them": counters of <paramref name="Kind"/>, or of any kind.</summary>
public sealed record CantHaveCounters(Selector Objects, string Kind = null) : Effect;

/// <summary>
/// A predicate that states a condition rather than something done ("is 1/1"), where the grammar reads predicates as
/// effects; asked as a condition ("if that creature is 1/1") it is the condition itself.
/// </summary>
public sealed record Holds(Condition Condition) : Effect;

/// <summary>"Can't have or gain flying": the keywords are taken from <paramref name="Objects"/> whatever would give them.</summary>
public sealed record CantHaveKeywords(Selector Objects, IReadOnlyList<string> Keywords) : Effect;

/// <summary>"Can't be equipped", "can't be enchanted by other auras": <paramref name="By"/> is "Equipment" or "Aura"; <paramref name="OtherOnly"/> spares the aura that says it.</summary>
public sealed record CantBeAttached(Selector Objects, string By, bool OtherOnly = false) : Effect;

/// <summary>"Count the number of permanents you control": the number the next sentence calls "that number".</summary>
public sealed record Tally(Quantity Amount) : Effect;

/// <summary>"This equipment can be attached only to a creature with toughness 4 or greater."</summary>
public sealed record AttachableOnlyTo(Selector Host) : Effect;

/// <summary>
/// "Players can cast spells and activate abilities only during their own turns", "each opponent can cast spells only
/// any time they could cast a sorcery": <c>When</c> is "OwnTurn" or "SorcerySpeed".
/// </summary>
public sealed record PlayOnlyWhen(Selector Player, string Verb, Selector What, bool Abilities, string When) : Effect;

/// <summary>"Creature cards in graveyards and libraries can't enter the battlefield."</summary>
public sealed record CantEnterBattlefield(Selector Objects) : Effect;

/// <summary>Among what a copy differs in: "except its name is {this}", the copy keeping the name of what became it; Name: "except it's … named prisoner zero", that name.</summary>
public sealed record KeepsName(string Name = null) : Effect;

/// <summary>
/// "If this card is in a graveyard, effects from spells named flame burst count it as a card named flame burst": while
/// the card is in a graveyard, a spell with that name counting cards with its name counts this one too.
/// </summary>
public sealed record CountsAsNamed(string Name) : Effect;

/// <summary>Among what a copy differs in: "except it doesn't copy that creature's color", the copy keeping the color of what became it.</summary>
public sealed record KeepsColor : Effect;

public sealed record PreventDamage(Quantity Amount, string Kind = null, Selector To = null, Selector Source = null, Duration Duration = null, bool ToAndBy = false, bool Divided = false, Effect Then = null) : Effect;

public sealed record Reveal(Selector Player, Selector What) : Effect;

public sealed record LookAt(Selector Player, Selector What, bool AnyTime = false) : Effect;

/// <summary>
/// "Reveal the first card you draw each turn", "… on each of your turns": a standing rule; the card is revealed by the
/// permanent as it's drawn, which "whenever you reveal a land card this way" reads.
/// </summary>
/// <summary>"Reveal the first card you draw each turn"; with <see cref="EachDraw"/>, "the chosen player reveals each card they draw".</summary>
public sealed record RevealFirstDraw(Selector Player = null, bool YourTurnsOnly = false, bool EachDraw = false) : Effect;

/// <summary>A player taking an extra turn.</summary>
/// <param name="Count">"An extra turn after this one for each coin that comes up heads": how many; one when absent.</param>
public sealed record ExtraTurn(Selector Player, bool AfterThisOne = false, Quantity Count = null) : Effect;

/// <summary>Additional land plays: "play an additional land this turn", "play two additional lands on each of your turns".</summary>
public sealed record ExtraLandPlays(Selector Player, Quantity Count, bool EachTurn = false, Duration Duration = null) : Effect;

/// <summary>An alternative cost offered within an effect: "if you attacked this turn, you may pay {u} rather than pay this spell's mana cost".</summary>
public sealed record AlternativeCostOffer(AlternativeCost Alternative) : Effect;

/// <summary>An effect that lasts for a duration stated apart from it: "until end of turn, you may play that card".</summary>
public sealed record Lasting(Effect Effect, Duration Duration) : Effect;

/// <summary>Objects granted a whole ability ("has '{t}: add one mana of any color'"), possibly with keywords alongside.</summary>
public sealed record GrantAbility(Selector Objects, Ability Ability, IReadOnlyList<KeywordInstance> Alongside = null, ActivationLimits Limits = null) : Effect;

public sealed record Mill(Selector Player, Quantity Count) : Effect;

/// <summary>A change to what spells or abilities cost.</summary>
/// <remarks><see cref="AtLeastOne"/>: "this effect can't reduce the mana in that cost to less than one mana". <see cref="ColoredOnly"/>: "this
/// effect reduces only the amount of colored mana you pay" (else a colored reduction the cost lacks that color for takes generic mana).</remarks>
public sealed record CostModification(Selector Spells, PayMana Amount, string Change, string Action = null, Quantity PerEach = null, Condition Condition = null, bool? AtLeastOne = null, Cost ExtraCost = null, bool ColoredOnly = false) : Effect;

/// <summary>Something done as an event happens rather than after it: "as {this} enters, choose an opponent".</summary>
public sealed record AsEventHappens(Event When, Effect Effect) : Effect;

/// <summary>"This ability still resolves if its target becomes illegal": a step of the ability it is said of.</summary>
public sealed record ResolvesRegardless : Effect;

/// <summary>A reflexive trigger: "when you do, …".</summary>
/// <param name="If">"When you exile a card this way": what must have happened in the steps before, instead of the last "you may" being taken.</param>
public sealed record WhenDone(Selector Player, Effect Effect, Condition If = null) : Effect;

public sealed record Regenerate(Selector Objects) : Effect;

/// <summary>A permanent becoming a creature or another kind of permanent, for a time.</summary>
public sealed record Animate(Selector Objects, Quantity Power = null, Quantity Toughness = null, IReadOnlyList<string> Colors = null, IReadOnlyList<string> Subtypes = null, IReadOnlyList<string> Types = null, StatsMod BaseStats = null, IReadOnlyList<KeywordInstance> Keywords = null, bool AllCreatureTypes = false, string Still = null, bool InAddition = false, Duration Duration = null, bool Transforms = false, bool? OnlyTheseColors = null) : Effect; // OnlyTheseColors: "a white Spirit in addition to its other types", its colors not among what is kept.

public sealed record DoesntUntap(Selector Objects, PhaseRef Step, Condition If = null, int? Steps = null, bool? Never = null) : Effect; // Never: "can't become untapped", by an effect either.

public sealed record CounterSpell(Selector Objects, ZoneRef To = null, Selector UnderControlOf = null, ObjectFilter Only = null) : Effect;

public sealed record ChangeTargets(Selector Spell, Selector To = null) : Effect;

public sealed record ChooseCards(Selector Chooser, Quantity Count, ObjectFilter Filter, Selector From, bool UpTo = false) : Effect;

/// <param name="OneEach">"For each of those tokens, you may attach an equipment you control to it": to each of them up to one, another each time.</param>
public sealed record Attach(Selector Attachment, Selector To, bool OneEach = false) : Effect;

/// <summary>An animated permanent keeping a type it had: "it's still a land".</summary>
public sealed record StillOfKind(IReadOnlyList<string> Kinds) : Effect;

public sealed record Transform(Selector Objects) : Effect;

/// <summary>A choice made as part of an effect: "choose an opponent", "choose a color".</summary>
/// <summary>A player choosing something: a kind of thing ("choose a color", "choose a creature type"), or an object or player ("choose a creature"), possibly with exceptions ("other than wall").</summary>
public sealed record ChooseEffect(Selector Chooser, IReadOnlyList<string> Kinds = null, IReadOnlyList<Selector> From = null, IReadOnlyList<string> Except = null, IReadOnlyList<int> Range = null, bool? AtRandom = null) : Effect;

/// <summary>Playing or casting a card: "cast it without paying its mana cost", "play that card this turn".</summary>
/// <param name="If">"You may play it if you control a kavu": what must hold each time it's played.</param>
/// <param name="Extra">A cost on top of the card's own, as it's cast this way: "a spell cast this way costs {2} more to cast".</param>
/// <param name="LandsEnterTapped">"Each land played this way enters tapped."</param>
/// <param name="OnePerCardType">"For each nonland card type, you may cast a spell of that type from among the exiled cards": one for each type.</param>
public sealed record PlayCard(Selector Player, Selector Card, string From = null, bool Free = false, Cost ByPaying = null, Duration Duration = null, Condition If = null, Cost Extra = null, bool LandsEnterTapped = false, bool? OnePerCardType = null, bool? CastOnly = null) : Effect; // CastOnly: "you may cast that card", which a land never is.

/// <summary>Objects becoming, or being, some aspects: a color, a type, a designation; "is a black zombie in addition to its other colors and types", "becomes white until end of turn".</summary>
public sealed record BecomesAspect(Selector Objects, IReadOnlyList<Term> Aspects, bool InAddition = false, bool Negated = false, Duration Duration = null, string Verb = null, bool? OnlyTheseColors = null) : Effect; // OnlyTheseColors: as of Animate.

public sealed record GainControl(Selector Player, Selector Objects, Duration Duration = null) : Effect;

/// <summary>A restriction on how mana just added may be spent.</summary>
public sealed record ManaRestriction(string Rule, IReadOnlyList<Playable> Uses) : Effect;

/// <summary>An effect that replaces the usual one: "… instead".</summary>
public sealed record Instead(Effect Effect) : Effect;

/// <remarks>
/// <see cref="ForEachTarget"/>: "copy that spell for each other creature you control that the spell could target. Each copy
/// targets a different one of those creatures": a copy for each such legal target other than the spell's own, aimed at it.
/// <see cref="Controller"/>: who controls the copies ("that player copies that spell"); the ability's controller when null.
/// </remarks>
public sealed record CopySpell(Selector Spell, Quantity Times = null, bool NewTargets = false, IrNode Except = null, Selector ForEachTarget = null, Selector Controller = null,
    // PerCopy: "choose any number of other creatures that spell could target and pay {2} for each of those creatures" (with
    // ForEachTarget). Optional: "target opponent may also copy that spell": the one who would copy it is asked.
    Cost PerCopy = null, bool? Optional = null) : Effect;
/// <summary>"Double the value of x", of a spell on the stack (Unbound Flourishing).</summary>
/// <remarks>With <paramref name="Becomes"/>, "the value of x becomes 5", of a spell or an activated ability.</remarks>
public sealed record DoubleX(Selector Spell, Quantity Becomes = null) : Effect;

public sealed record GetEnergy(Selector Player, Quantity Amount) : Effect;

/// <summary>A forced attack or block: "attacks each combat if able".</summary>
public sealed record MustCombat(Selector Objects, IReadOnlyList<string> Actions, string Period = null, PlayerSelector Defender = null, bool? Goaded = null) : Effect; // Goaded: "other creatures with the same name as this creature are goaded", for as long as it says so.

/// <summary>A replacement effect: what would happen, and what happens instead.</summary>
public sealed record Replacement(Event Would, Effect Instead, Duration Duration = null, bool NextTime = false) : Effect;

/// <summary>An effect done once per counted thing: "draw a card for each creature you control".</summary>
public sealed record ForEachOf(Effect Effect, Quantity Count) : Effect;

/// <summary>
/// A permission that ignores a keyword: "can attack as though it didn't have defender"; "can be the target of spells and
/// abilities you control as though it didn't have hexproof", with <see cref="By"/> whose spells and abilities.
/// </summary>
public sealed record CanAsThough(Selector Objects, string Action, string Keyword, bool Had, Selector Blocked = null, Duration During = null, Duration Duration = null, Selector By = null) : Effect;

public sealed record CantBeRegenerated(Selector Objects, Duration Duration = null) : Effect;

/// <summary>Revealing cards from the top of a library until one of some kind turns up.</summary>
/// <param name="AtMost">"Until an artifact card or x cards are revealed, whichever comes first": no more than that many.</param>
public sealed record RevealUntil(Selector Player, string Verb, ZoneRef Library, Event Until, Quantity AtMost = null) : Effect;

/// <summary>A standing permission to play cards from somewhere other than the hand, or from among particular cards ("from among those cards").</summary>
public sealed record MayPlayFrom(Selector Player, IReadOnlyList<Playable> Plays, ZoneRef From, bool Free = false, Cost Using = null, Duration Duration = null, Selector Among = null, bool? OnePerPermanentType = null) : Effect
{
    /// <summary>"… from other players' graveyards as though those cards were in your graveyard": only what could be played from your own, by a permission or ability that says so.</summary>
    public bool? AsThoughYours { get; init; }
}

/// <summary>The alternative to a preceding condition or choice: "otherwise, …".</summary>
public sealed record Otherwise(Effect Effect) : Effect;

/// <summary>Setting power and/or toughness to an amount: "{this}'s power and toughness are each equal to the number of swamps you control".</summary>
public sealed record SetStats(Selector Objects, string Which, Quantity Amount) : Effect;

/// <summary>Creatures that must be blocked if able: "must be blocked this turn if able".</summary>
public sealed record MustBeBlocked(Selector Objects, Duration Duration = null, int? ByAtLeast = null) : Effect;

/// <summary>"Counters remain on {this} as it moves to any zone other than a player's hand or library".</summary>
public sealed record KeepsCounters(Selector Objects) : Effect;

/// <summary>"Triggered abilities you control can't cause you to sacrifice or exile creature tokens you control": the permanents spared.</summary>
public sealed record TriggersCantRemove(ObjectFilter Filter) : Effect;

/// <summary>"Reselect which player or permanent target attacking creature is attacking".</summary>
/// <remarks><paramref name="To"/>: "those creatures are now attacking that player", with nothing to choose.</remarks>
public sealed record ReselectAttack(Selector Objects, Selector To = null) : Effect;

/// <summary>Creatures already on the battlefield put into the attack under way: "it's attacking that player".</summary>
/// <remarks><paramref name="WhereAttacked"/>: you choose among what is being attacked ("a player or planeswalker that opponent is attacking").</remarks>
public sealed record JoinsAttack(Selector Objects, bool? WhereAttacked = null) : Effect;

/// <summary>Creatures that assign no combat damage: "assigns no combat damage this turn".</summary>
public sealed record AssignsNoCombatDamage(Selector Objects, Duration Duration = null) : Effect;

/// <summary>
/// "Note your life total": a number noted for the source, read back as its chosen number ("the last noted life total for this
/// enchantment"). Noting again replaces what was noted.
/// </summary>
public sealed record NoteNumber(Quantity Amount) : Effect;

/// <summary>
/// "Note the type of mana spent to pay this activation cost": recorded for the source as its chosen color, read back as "this
/// artifact's last noted type". Noting again replaces what was noted.
/// </summary>
public sealed record NoteManaType() : Effect;

/// <summary>"Reorder your graveyard at random": the order of its cards, by lot.</summary>
public sealed record ReorderGraveyardAtRandom(PlayerSelector Player) : Effect;

/// <summary>
/// "Each player may bid life. You start the bidding with a bid of 0 (of any number, when Opening is null). In turn order, each player may top
/// the high bid. The bidding ends if the high bid stands." Bidders, when given, are who bid ("you and target spell's controller"); otherwise
/// each player. What follows reads the high bid as X, the high bidder as "that player" (or by Binding, "the high bidder"), and "if you win
/// the bidding" as did.
/// </summary>
public sealed record BidLife(Quantity Opening = null, Selector Bidders = null, string Binding = null) : Effect;

/// <summary>
/// "Each player secretly chooses a number. Then those numbers are revealed." What follows reads the highest number as X, the players who
/// chose it as Binding ("each player with the highest number"), and "if you are one of those players" as did. Min is the least each may
/// choose ("hides at least one item"); Lowest reads the lowest instead; EachLosesTheirs has each player lose life equal to their own number
/// ("each player loses life equal to the number of items they revealed").
/// </summary>
/// <param name="Max">"Each secretly choose 1, 2, or 3": the most that may be chosen.</param>
/// <param name="Match">"If they match": whether every number is the same is what "if you do" asks after.</param>
public sealed record SecretNumbers(string Binding = null, int Min = 0, bool Lowest = false, bool EachLosesTheirs = false, int? Max = null, bool? Match = null, string NotLowestBinding = null) : Effect;

/// <summary>
/// "Starting with you, each player may pay any amount of life. Repeat this process until no one pays life." Then, for each player, what
/// follows (<paramref name="Then"/>) with X the life that player paid this way ("creates a 1/1 black rat creature token for each 1 life").
/// </summary>
public sealed record PayLifeRounds(Effect Then) : Effect;

/// <summary>A life total set to an amount: "target player's life total becomes 20".</summary>
public sealed record SetLifeTotal(Selector Player, Quantity Amount) : Effect;

/// <summary>
/// Two players each getting the life total the other had: "exchange life totals with target opponent" (the one who
/// acts and <see cref="With"/>), "two target players exchange life totals" (<see cref="Players"/> are the two).
/// </summary>
public sealed record ExchangeLifeTotals(Selector Players, Selector With = null) : Effect;

/// <summary>"Exchange target opponent's life total with this creature's toughness": each becomes what the other was.</summary>
public sealed record ExchangeLifeWithStat(Selector Player, CharacteristicOf Stat) : Effect;

/// <summary>Control of the objects exchanged: "exchange control of this creature and target creature".</summary>
public sealed record ExchangeControl(IReadOnlyList<Selector> Objects) : Effect;

/// <summary>"All damage is dealt as though its source had wither", "all damage is dealt to you as though its source had infect": what damage does, whatever its source has.</summary>
public sealed record DamageDealtAsThough(string Keyword, Selector To = null) : Effect;

/// <summary>"Non-Human Werewolves you control can't transform."</summary>
public sealed record CantTransform(Selector Objects) : Effect;

/// <summary>"Exchange your graveyard and library", "exchange your hand and graveyard": every card in each of a player's two zones goes to the other.</summary>
public sealed record ExchangeZones(Selector Player, string First, string Second) : Effect;

/// <summary>
/// Damage that can't be prevented: the damage just dealt (<paramref name="Which"/>), or any damage a source would deal; only
/// what would be dealt <paramref name="To"/> a recipient where one is named ("damage that would be dealt to that creature
/// this turn can't be prevented"), and with <paramref name="NoRedirect"/> not dealt instead to anything else either ("…
/// can't be prevented or dealt instead to another permanent or player").
/// </summary>
public sealed record DamageCantBePrevented(string Which = null, Selector Source = null, Duration Duration = null, Selector To = null, bool NoRedirect = false) : Effect;

/// <summary>Dice rolled: "roll a d20".</summary>
/// <remarks><see cref="Modifier"/>: added to the total ("roll a d20 and subtract the number of cards in your hand"), counted after the roll.</remarks>
/// <remarks><see cref="ChooseOne"/>: "roll two d8 and choose one result": the roller keeps one die as the result, the other is read as "the other result".</remarks>
public sealed record RollDice(Selector Player, Quantity Count, int Faces, int IgnoreLowest = 0, Quantity Modifier = null, bool ChooseOne = false) : Effect;

/// <summary>Players who can't gain life: "your opponents can't gain life this turn".</summary>
public sealed record CantGainLife(Selector Player, Duration Duration = null, bool RestOfGame = false) : Effect;

/// <summary>Creatures removed from combat: "remove target blocking creature from combat".</summary>
public sealed record RemoveFromCombat(Selector Objects, bool Unblock = false) : Effect;

/// <summary>
/// "Then it blocks an attacking creature of your choice", "you may have it block an attacking creature of your choice": the
/// <paramref name="Blocker"/> blocks an attacking creature <paramref name="Chooser"/> picks (any attacker, as the effect says so).
/// </summary>
public sealed record BlocksAttacker(Selector Blocker, Selector Chooser = null, bool Optional = false) : Effect;

/// <summary>Power and toughness switched: "switch target creature's power and toughness until end of turn".</summary>
public sealed record SwitchStats(Selector Objects, Duration Duration = null) : Effect;

/// <summary>Objects turned face up or face down.</summary>
public sealed record TurnFace(Selector Objects, string Direction) : Effect;

/// <summary>Objects separated into piles: "separate all creatures target player controls into two piles".</summary>
/// <summary>"Each player separates all nontoken lands they control into two piles": <see cref="By"/> names who separates (an opponent when null).</summary>
public sealed record SeparateIntoPiles(Selector Objects, int Piles, bool FaceDown = false, Selector By = null) : Effect
{
    /// <summary>"Into two face-down piles": neither is seen by the other player, where <see cref="FaceDown"/> alone is "a face-down pile and a face-up pile".</summary>
    public bool? AllFaceDown { get; init; }
}

/// <summary>Power and/or toughness doubled: "double target creature's power until end of turn".</summary>
public sealed record DoubleStats(Selector Objects, string Which, Duration Duration = null, int Factor = 2) : Effect;

/// <summary>Mana spendable as though it were another kind: "you may spend mana as though it were mana of any color to cast that spell".</summary>
/// <summary>
/// What the mana an ability just made does to the spell it's spent on, if it's spent on one <see cref="On"/> names: "if that
/// mana is spent on a creature spell, it gains haste", "if any of that mana is spent on a creature spell, …" (<see cref="Any"/>),
/// "when that mana is spent to cast an instant or sorcery spell, copy that spell" (<see cref="Trigger"/>: a triggered ability).
/// </summary>
public sealed record ManaSpentRider(Selector On, Effect Effect, bool Trigger = false, bool Any = false) : Effect;

public sealed record SpendManaAsThough(Selector Player, string Spent = null, string AsThough = null, IReadOnlyList<Playable> For = null) : Effect;

/// <summary>A choice among named options: "choose khans or dragons", or several distinct ones ("choose two abilities from among first strike, vigilance, and lifelink").</summary>
public sealed record ChooseOption(Selector Chooser, IReadOnlyList<Term> Options, int? Count = null) : Effect;

/// <summary>Crewing or saddling with power counted as greater: "crews vehicles as though its power were 2 greater".</summary>
public sealed record CrewsAsThoughPowerGreater(Selector Objects, string Action, Quantity Amount) : Effect;

/// <summary>"This creature crews Vehicles using its toughness rather than its power", "saddles Mounts and crews Vehicles using its toughness".</summary>
public sealed record CrewsUsingToughness(Selector Objects, string Action) : Effect;

/// <summary>
/// "Planeswalkers you control aren't put into their owners' graveyards for having 0 loyalty": the objects a state-based rule passes
/// over. <see cref="Rule"/> names the rule ("ZeroLoyalty").
/// </summary>
public sealed record StateRuleExemption(Selector Objects, string Rule) : Effect;

/// <summary>
/// "You can't choose an untapped creature as this spell's target as you cast it": what a target chosen as the spell is cast must also
/// be (<see cref="Filter"/>'s qualifiers). Not a condition of the target's legality afterwards, nor of a copy's targets.
/// </summary>
public sealed record CastTargetRestriction(ObjectFilter Filter) : Effect;

/// <summary>"Your devotion to each color and each combination of colors is increased by one": added to a player's devotion.</summary>
public sealed record DevotionIncrease(Selector Player, Quantity Amount) : Effect;

/// <summary>
/// The vehicle crewed some other way than by tapping creatures ("you may remove a loyalty counter from a planeswalker you control rather
/// than pay this vehicle's crew cost"): it becomes an artifact creature until end of turn and becomes crewed, as crewing makes it.
/// </summary>
public sealed record BecomeCrewed(Selector Objects) : Effect;

/// <summary>"As you cascade, you may put a land card from among the exiled cards onto the battlefield tapped": before the choice whether to cast the nonland card.</summary>
public sealed record CascadePutsALand(bool Tapped = false) : Effect;

/// <summary>"Ward abilities of those creatures don't trigger": the abilities a keyword gives the objects don't trigger.</summary>
public sealed record KeywordDoesntTrigger(Selector Objects, string Keyword) : Effect;

/// <summary>"The next time target land would be destroyed this turn, remove all damage marked on it instead."</summary>
public sealed record DestructionRemovesDamage(Selector Objects) : Effect;

/// <summary>
/// "As long as a creature card with flying is in a graveyard, this creature has flying. The same is true for fear, first strike, …":
/// the objects have each of <see cref="Keywords"/> any of <see cref="From"/> has ("Landwalk" and "Protection" for any of their kind).
/// With a <see cref="Duration"/> it's done once: they gain what is there now, for so long (Concerted Effort).
/// </summary>
public sealed record SharesKeywords(Selector Objects, Selector From, IReadOnlyList<string> Keywords, Duration Duration = null) : Effect;

/// <summary>"Each spell that would cost less than three mana to cast costs three mana to cast": the generic part makes up the difference.</summary>
public sealed record SpellCostFloor(Quantity Minimum) : Effect;

/// <summary>"Unlock a locked door of target Room you control", without paying; <see cref="OrLock"/> for "lock or unlock a door of".</summary>
public sealed record UnlockDoors(Selector Rooms, bool OrLock = false) : Effect;

/// <summary>"Permanents your opponents control can't be turned face up", "it can't be turned face up".</summary>
public sealed record CantBeTurnedFaceUp(Selector Objects) : Effect;

/// <summary>The preceding ability extended to more keywords or more objects: "the same is true for fear, first strike, …".</summary>
public sealed record SameIsTrueFor(IReadOnlyList<KeywordInstance> Keywords = null, Selector Objects = null) : Effect;

/// <summary>Playing with the top card of a library revealed.</summary>
public sealed record PlayWithTopCardRevealed(Selector Player) : Effect;
/// <summary>"You draw cards from the bottom of your library rather than the top" (River Song).</summary>
public sealed record DrawsFromBottom(Selector Player) : Effect;

/// <summary>
/// "Change the text of target spell or permanent by replacing all instances of one color word with another": the kinds of
/// word that may be replaced ("Color", "BasicLandType", "CreatureType"; one is chosen when there are several), words the new
/// one can't be ("the new creature type can't be wall"), and how long ("until end of turn"; indefinitely when null). With
/// <paramref name="To"/> the new word is that one ("replacing all instances of one creature type with vampire").
/// </summary>
public sealed record ChangeText(Selector Objects, IReadOnlyList<string> Words, Duration Duration = null, IReadOnlyList<string> NotTo = null, string To = null) : Effect;

/// <summary>"You may pay {w} to end this effect": the closing step of an ability whose lasting effects hold until their controller pays to end them.</summary>
public sealed record PayToEnd(Cost Cost) : Effect;

/// <summary>A granted keyword's cost defined as the card's mana cost: "the madness cost is equal to its mana cost".</summary>
public sealed record KeywordCostIsManaCost(string Keyword, Selector Of, IReadOnlyList<string> Less = null) : Effect;

/// <summary>Mana that doesn't empty as steps and phases end.</summary>
public sealed record ManaDoesntEmpty(Duration Duration = null) : Effect;

/// <summary>A card that may begin the game on the battlefield from the opening hand.</summary>
/// <param name="NotStartingPlayer">"If … you're not the starting player": only for a player who doesn't take the first turn.</param>
/// <param name="Then">"… on the battlefield with a luck counter on it. If you do, exile a card from your hand": what follows, done for the card.</param>
public sealed record BeginGameOnBattlefield(bool NotStartingPlayer = false, Effect Then = null) : Effect;

/// <summary>
/// "Target player activates a mana ability of each land they control. Then that player loses all unspent mana and you add the mana lost
/// this way": each untapped land of theirs tapped for mana, then their pool emptied; with <paramref name="ToYou"/>, what they lost is added
/// to yours. How much was lost is "that much" after it.
/// </summary>
public sealed record ManaDrained(Selector Player, bool ToYou = false) : Effect;

/// <summary>
/// "Any time you could mulligan and this card is in your hand, you may exile all the cards from your hand, then draw that many cards":
/// offered with each mulligan decision while the card is in the hand, and not a mulligan itself.
/// </summary>
public sealed record ExileHandWhenYouCouldMulligan : Effect;

/// <summary>"Black and/or red permanents and spells are colorless sources of damage": as they deal damage, the sources named have no color.</summary>
public sealed record DamageSourcesColorless(Selector Sources) : Effect;

/// <summary>
/// "Rather than the attacking player, you assign the combat damage of each creature attacking you. You can divide that creature's combat
/// damage as you choose among any of the creatures blocking it": the defending player named divides each blocked attacker's damage.
/// </summary>
public sealed record DefenderAssignsCombatDamage(Selector Player) : Effect;

/// <summary>Creatures that assign combat damage by their toughness rather than their power (the Doran rule).</summary>
public sealed record AssignsDamageByToughness(Selector Objects, Duration Duration = null) : Effect;

/// <summary>Creatures whose damage already dealt is healed as new damage is dealt to them ("instead that damage is dealt, but all other damage already dealt to him is healed").</summary>
public sealed record HealedByNewDamage(Selector Objects) : Effect;

/// <summary>
/// Planeswalkers that keep a loyalty counter through damage: "if damage dealt to a planeswalker you control of the chosen type would
/// result in all loyalty counters on it being removed, instead all but one of those counters are removed".
/// </summary>
public sealed record KeepsOneLoyalty(Selector Objects) : Effect;

/// <summary>Creatures that, with negative power, assign combat damage as though their power were positive.</summary>
public sealed record AssignsDamageAsThoughPowerPositive(Selector Objects) : Effect;

/// <summary>Creatures that station permanents using their toughness rather than their power.</summary>
public sealed record StationsByToughness(Selector Objects) : Effect;

/// <summary>A player's maximum hand size set to an amount or changed by one (signed): "your maximum hand size is two", "each opponent's maximum hand size is reduced by one".</summary>
public sealed record MaximumHandSize(Selector Player, Quantity Size = null, Quantity Change = null, bool RestOfGame = false) : Effect;

/// <summary>Objects having every ability of a category that other objects have: "has all activated abilities of all creature cards exiled with it".</summary>
public sealed record GainAbilitiesOf(Selector Objects, Selector From, string Category, Duration Duration = null) : Effect;

/// <summary>
/// Objects having some characteristics of another object: "has the power, toughness, and creature types of the last
/// creature card exiled with it. it's still a shapeshifter." <paramref name="Characteristics"/> names which ("Power",
/// "Toughness", "CreatureTypes"); with <paramref name="Latest"/>, of those <paramref name="From"/> names, the one most
/// recently put where it is; <paramref name="Still"/> is a creature type kept besides those taken.
/// </summary>
public sealed record HasCharacteristicsOf(Selector Objects, Selector From, IReadOnlyList<string> Characteristics, bool Latest = false, string Still = null) : Effect;

/// <summary>The Ward cycle's exception: the protection this aura grants doesn't make the aura fall off; with
/// <paramref name="Yours"/>, nor any other aura or equipment its controller controls; with <paramref name="Auras"/>, nor any aura at all
/// ("this effect doesn't remove auras", Spectra Ward).</summary>
public sealed record ProtectionDoesntRemoveThis(bool Yours = false, bool Auras = false) : Effect;

/// <summary>Blocked creatures that assign their combat damage to the player or planeswalker they attack anyway.</summary>
/// <summary>"If this creature is unblocked, you may have it assign its combat damage to a creature defending player controls" (Cunning Giant).</summary>
public sealed record AssignsDamageToADefendingCreature(Selector Objects = null) : Effect;

public sealed record AssignsDamageAsThoughUnblocked(Selector Objects, Duration Duration = null) : Effect;

/// <summary>
/// "You may assign this creature's combat damage divided as you choose among defending player and/or any number of creatures they
/// control": blocked or not, its controller may divide its combat damage freely among the defending player and that player's creatures.
/// </summary>
public sealed record DividesCombatDamageAmongDefenders(Selector Objects) : Effect;

/// <summary>"If an opponent would face a villainous choice, they face that choice an additional time."</summary>
public sealed record FacesChoicesAgain(Selector Player) : Effect;

/// <summary>Something players can't do: "players can't search libraries", "you can't get poison counters".</summary>
public sealed record PlayerCant(Selector Player, string Action, Duration Duration = null) : Effect;

/// <summary>Triggered abilities of some permanents triggering an additional time when a kind of event causes them to (Panharmonicon), or whenever they trigger (no cause).</summary>
public sealed record AdditionalTriggers(Selector Cause, string Event, Selector Source) : Effect;

/// <summary>It becoming day or night: "it becomes night".</summary>
public sealed record SetDayNight(string State) : Effect;

/// <summary>Damage that would take a life total below a floor leaves it at an amount instead (Platinum Angel's cousins).</summary>
public sealed record LifeTotalFloor(Selector Player, Quantity Floor, Quantity ReducedTo) : Effect;

/// <summary>"End the turn."</summary>
public sealed record EndTheTurn(bool CombatOnly = false) : Effect;

/// <summary>Playing with a hand revealed: for as long as a permanent has the rule, or for the duration an effect gives it.</summary>
public sealed record PlayWithHandRevealed(Selector Player, Duration Duration = null) : Effect;

/// <summary>Events of some objects not causing abilities to trigger: "creatures entering don't cause abilities to trigger".</summary>
/// <param name="Holders">"… of permanents your opponents control": whose abilities don't trigger; everyone's when null.</param>
public sealed record EventsDontTrigger(Selector Objects, IReadOnlyList<string> Events, Selector Holders = null) : Effect;

/// <summary>Exerting a permanent: it won't untap during its controller's next untap step.</summary>
public sealed record Exert(Selector Objects) : Effect;

/// <summary>Controlling another player for a period: "you control target player during that player's next turn".</summary>
public sealed record ControlPlayer(Selector Player, string Period, Selector By = null) : Effect;

/// <summary>
/// "You may activate the loyalty abilities of planeswalkers you control twice each turn rather than only once": a
/// second activation each turn for the abilities named; with a <paramref name="Duration"/>, for this turn only.
/// </summary>
public sealed record ActivateTwice(Selector Abilities, Duration Duration = null, bool OneMore = false) : Effect;

/// <summary>
/// A change to what a permanent tapped for mana produces. "If a land is tapped for mana, it produces {b} instead of any
/// other type and amount": <paramref name="Instead"/> is the symbol, "Colorless" or "ChosenColor", <paramref name="AndAmount"/>
/// whether a single mana replaces whatever amount it would have made, <paramref name="AtLeast"/> the amount it must be
/// tapped for ("two or more mana"). "If you tap a permanent for mana, it produces twice as much of that mana instead":
/// <paramref name="By"/> is who taps it, <paramref name="Times"/> the factor. <paramref name="Of"/> narrows what's replaced:
/// "Color" for "instead of any other color" (colorless mana stays), a symbol for "instead of white mana"; null is any type.
/// <paramref name="Instead"/> "TheChosenColor" is the color chosen for the change's source.
/// </summary>
public sealed record ManaProductionChange(Selector Tapped, Selector By = null, string Instead = null, bool AndAmount = false, Quantity AtLeast = null, int Times = 1, string Of = null) : Effect;

/// <summary>
/// "Spend only mana produced by basic lands to cast this spell": the mana that may pay for <paramref name="Spells"/>
/// (null for this spell) is only mana that <paramref name="Sources"/> produced.
/// </summary>
public sealed record SpendOnlyManaFrom(Selector Sources, Selector Spells = null) : Effect;

/// <summary>"Double the amount of each type of unspent mana you have": as much again of each type of mana <paramref name="Player"/> has.</summary>
public sealed record DoubleMana(Selector Player) : Effect;

/// <summary>
/// One object chosen among some for each of several things: for each keyword named ("a card with flying, a card with first strike, and so on"),
/// or for each different value of a characteristic among them ("for each different power among creatures, choose a creature with that power").
/// What was chosen is bound as "#chosen", and what wasn't as "#unchosen".
/// </summary>
public sealed record ChooseForEach(Selector Among, IReadOnlyList<string> Keywords = null, string Characteristic = null) : Effect;

/// <summary>"Each player chooses a color. Then exile each permanent unless it's colorless or it's only the color its controller chose."</summary>
public sealed record ExileAllButChosenColors() : Effect;

/// <summary>Abilities that may be activated any time one could cast an instant, perhaps on any player's turn.</summary>
public sealed record ActivateAnyTime(Selector Abilities, bool AnyPlayersTurn = false, Duration Duration = null) : Effect;

/// <summary>A limit on how many creatures can attack or block each combat: "no more than two creatures can attack each combat".</summary>
public sealed record CombatantLimit(Quantity Count, string Action, Selector Recipient = null) : Effect;
