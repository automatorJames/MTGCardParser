namespace MTGRulesIR.Model;

/// <summary>An amount: a number, X, a count of something, or an amount the text names only by what it depends on.</summary>
public abstract record Quantity : IrNode
{
    public static implicit operator Quantity(int value) => new Fixed(value);
}

public sealed record OpaqueQuantity(string Text, string Glyph) : Quantity, IOpaque;

public sealed record Fixed(int Value) : Quantity;

/// <summary>A variable named in the text: "x".</summary>
public sealed record Variable(string Name) : Quantity;

/// <summary>An amount as it was when the spell was cast: "for each modified creature you controlled as you cast this spell".</summary>
public sealed record AsCast(Quantity Of) : Quantity;

/// <summary>The number of objects a selector picks out ("the number of swamps you control", "for each creature you control").</summary>
public sealed record CountOf(Selector Of) : Quantity;

/// <summary>"The greatest number of creatures you control that have a creature type in common": the most of them that share one.</summary>
public sealed record MostInCommon(Selector Of, string Aspect) : Quantity;

/// <summary>"The total power of creatures you control": a characteristic summed over a group.</summary>
public sealed record TotalOf(Selector Of, string Characteristic) : Quantity;

/// <summary>A player's life total.</summary>
public sealed record LifeTotal(Selector Player) : Quantity;

/// <summary>An amount an earlier effect on the line produced: "the life lost this way", "the damage prevented this way".</summary>
public sealed record AmountThisWay(string Kind) : Quantity;

/// <summary>A characteristic of an object, as an amount: "its power", "that creature's toughness".</summary>
public sealed record CharacteristicOf(Selector Of, string Characteristic) : Quantity;

public sealed record Negated(Quantity Of) : Quantity;

public sealed record Product(Quantity Left, Quantity Right) : Quantity;

/// <summary>An amount card text names by a word rather than a number: "all", "any number", "one or more", "that many".</summary>
public sealed record Special(string Kind) : Quantity;

/// <summary>A power/toughness pair or change: "1/1", "+2/+2".</summary>
public sealed record StatsMod(Quantity Power, Quantity Toughness) : IrNode;

/// <summary>How long an effect lasts.</summary>
public abstract record Duration : IrNode;

public sealed record OpaqueDuration(string Text, string Glyph) : Duration, IOpaque;

/// <summary>Until a point in a turn: "until end of turn", "until your next upkeep".</summary>
public sealed record UntilPhase(PhaseRef Phase) : Duration;

/// <summary>For the rest of the current turn or combat.</summary>
public sealed record ThisTurn(string Period = "Turn") : Duration;

/// <summary>While a condition holds: "as long as you control a forest".</summary>
public sealed record While(Condition Condition) : Duration;

/// <summary>Until the card leaves the battlefield.</summary>
public sealed record UntilThisLeaves : Duration;

/// <summary>"For the rest of the game".</summary>
public sealed record RestOfGame : Duration;

/// <summary>Until an event happens: "until this card is cast from exile".</summary>
public sealed record UntilEvent(Event Event) : Duration;

/// <summary>A step or phase, and whose: "your upkeep", "each player's upkeep", "end of turn", "your next end step".</summary>
/// <param name="LaterTurn">"The end step on your next turn": not this turn's, though it is still to come. False, "your next main phase this turn": no other turn's.</param>
public sealed record PhaseRef(string Phase, string Part = null, Selector Whose = null, bool Next = false, bool? LaterTurn = null) : IrNode;

/// <summary>A fact about the game that an effect or trigger depends on.</summary>
public abstract record Condition : IrNode;

public sealed record OpaqueCondition(string Text, string Glyph) : Condition, IOpaque;

/// <summary>A count of objects compared with a threshold: "there are seven or more cards in your graveyard".</summary>
public sealed record CountCondition(Selector Of, Comparison Comparison, Quantity Threshold) : Condition;

/// <summary>A player controlling (or not) what a selector picks out: "you control a forest", "you don't control an ogre".</summary>
public sealed record Controls(Selector Player, Selector Objects, bool Negated = false, string Connective = null, string Tense = null) : Condition;

/// <summary>How an earlier choice, requirement or flip came out: "if you do", "if the player doesn't", "if you win the flip".</summary>
public sealed record OutcomeCondition(Selector Player, string Result) : Condition;

/// <summary>The card itself is on the battlefield.</summary>
public sealed record SelfOnBattlefield : Condition;

/// <summary>An object named earlier is (or isn't) of some kinds: "it's a creature card".</summary>
public sealed record IsKind(Selector Object, IReadOnlyList<Term> Kinds, bool Negated = false, ObjectFilter Qualified = null) : Condition;

public sealed record And(IReadOnlyList<Condition> Conditions) : Condition;

public sealed record Or(IReadOnlyList<Condition> Conditions) : Condition;

/// <summary>What a triggered ability waits for.</summary>
public abstract record Event : IrNode;

public sealed record OpaqueEvent(string Text, string Glyph) : Event, IOpaque;

/// <summary>Something happening to objects a selector picks out: they enter, die, attack, become tapped, …</summary>
/// <summary>
/// Something happening to an object: the events by name, the controller it happens under, how often or when it
/// counts, a condition on it, what targets it (for becoming a target), and whose zone it concerns ("is put into an
/// opponent's graveyard"). <see cref="ObjectEvent.Exactly"/>: "if at least one permanent or player was dealt exactly 2 of that damage".
/// </summary>
public sealed record ObjectEvent(Selector Subject, IReadOnlyList<string> Events, Selector UnderControlOf = null, string Only = null, Condition While = null, string By = null, Controlled ByController = null, Selector ZoneOwner = null, Selector Other = null, Selector Actor = null, CounterSpec Counters = null, Quantity Exactly = null) : Event;

/// <summary>Something that happened in the turn, named: "a creature died", "you attacked", "you gained life".</summary>
public sealed record NamedEvent(string Kind, Quantity Amount = null) : Event;

/// <summary>A creature meeting another in combat: "blocks or becomes blocked by a non-wall creature".</summary>
public sealed record CombatEncounterEvent(Selector Subject, string Encounter, Selector Other) : Event;

/// <summary>A point in a turn arriving: "at the beginning of your upkeep".</summary>
public sealed record PhaseEvent(PhaseRef At) : Event;

/// <summary>A player casting a spell the filter admits; <paramref name="CopyOnly"/>: copying one instead ("whenever you copy a spell").</summary>
public sealed record SpellCastEvent(Selector Caster, Selector Spell, bool OrCopy = false, Condition While = null, bool NextThisTurn = false, bool? CopyOnly = null) : Event;

/// <summary>What is paid to activate an ability or cast a spell.</summary>
public abstract record Cost : IrNode;

public sealed record OpaqueCost(string Text, string Glyph) : Cost, IOpaque;

/// <summary><paramref name="XColor"/> is the color the cost's X must be paid in ("spend only red mana on x").</summary>
public sealed record PayMana(IReadOnlyList<string> Symbols, string XColor = null, bool? ChosenColorOnly = null) : Cost;

/// <summary>"{t}".</summary>
public sealed record TapSelf : Cost;

/// <summary>"{q}".</summary>
public sealed record UntapSelf : Cost;

public sealed record PayLife(Quantity Amount) : Cost;

/// <summary>"Pay its mana cost", "its mana cost reduced by {2}": the mana cost of the object named, less what is taken off.</summary>
public sealed record PayManaCostOf(Selector Of, IReadOnlyList<string> Less = null) : Cost;
/// <summary>"Equip {x}, where x is that artifact's mana value": generic mana as much as Amount says, read as the cost is paid.</summary>
public sealed record PayGenericMana(Quantity Amount) : Cost;

/// <summary>A cost that is an action: sacrificing, discarding, exiling, tapping another permanent, removing counters.</summary>
public sealed record ActionCost(Effect Action) : Cost;

/// <summary>One of several costs, the payer's choice: "{r}{r} or 2 life".</summary>
public sealed record CostChoice(IReadOnlyList<Cost> Options) : Cost;

/// <summary>Several costs paid together: "{1}{g}, pay 3 life".</summary>
public sealed record CompoundCost(IReadOnlyList<Cost> Parts) : Cost;

/// <summary>A zone, and whose when it's a player's: "your hand", "its owner's graveyard", "the battlefield".</summary>
public sealed record ZoneRef(string Zone, Selector Owner = null, string Position = null, string Order = null, string State = null, CounterSpec WithCounters = null) : IrNode;

/// <summary>An amount at or beyond a bound: "two or more" (">="), "two or fewer" ("<=").</summary>
public sealed record Bound(Quantity Value, Comparison Comparison) : Quantity;

/// <summary>Any one of several numbers: "with mana value 4 or 5", "with power 4, 5, or 6".</summary>
public sealed record AnyOf(IReadOnlyList<Quantity> Values) : Quantity;

/// <summary>A scaled amount with its rounding: "half the number of zombies you control, rounded down".</summary>
public sealed record Scaled(Quantity Base, string Factor, string Rounding = null) : Quantity;

/// <summary>Mana of a color chosen as it's added: "one mana of any color".</summary>
public sealed record ManaChoice(Quantity Count, string Choice, IReadOnlyList<string> Among = null, Selector Producer = null) : ManaOption;

/// <summary>Throughout a step, phase or turn: "during your upkeep".</summary>
public sealed record DuringPhase(PhaseRef Phase) : Duration;

/// <summary>An object being, or not being, some things: "{this} is tapped", "it isn't a creature", "that creature was a human".</summary>
public sealed record ObjectIs(Selector Object, IReadOnlyList<Term> Aspects, bool Negated = false, string Tense = null) : Condition;

/// <summary>Something happened earlier in a span: "you attacked this turn", "a creature died this turn".</summary>
public sealed record Happened(Event Event, string Span) : Condition;

/// <summary>Whether an effect was done: "if you sacrifice a creature" as a condition on having done so.</summary>
public sealed record Did(Effect Effect) : Condition;

/// <summary>How much mana, and of what color and from what, was spent to cast or activate something.</summary>
public sealed record ManaSpent(Quantity Amount, Selector For, string Color = null, bool Exactly = false, Selector From = null) : Condition;

/// <summary>"For each creature type noted for target permanent": how many different ones were (<see cref="NoteCreatureType"/>).</summary>
public sealed record CreatureTypesNoted(Selector For) : Quantity;

/// <summary>"If that creature shares a color with the mana that land produced": the mana made as <see cref="Producer"/> was last tapped for mana.</summary>
public sealed record SharesColorWithManaMade(Selector Object, Selector Producer) : Condition;

/// <summary>Whether a player has a designation: "you have the city's blessing".</summary>
public sealed record HasDesignation(Selector Player, string Designation) : Condition;

/// <summary>"Each opponent who voted for a choice you voted for" (<paramref name="Agreed"/>), "who voted for a choice you didn't vote for": the player's votes in the last vote against the controller's.</summary>
public sealed record VotedLikeYou(Selector Player, bool Agreed) : Condition;

/// <summary>"Put that many stun counters on it" after "for each creature with one or more votes": the votes the object got in the last vote.</summary>
public sealed record VotesOn(Selector Object) : Quantity;

/// <summary>"A number from 0 to 5 chosen at random": a whole number from <paramref name="Min"/> to <paramref name="Max"/>, chosen as it's read.</summary>
public sealed record RandomNumber(Quantity Min, Quantity Max) : Quantity;

/// <summary>The number of votes <paramref name="Option"/> got in the last vote: "for each time vote", "the number of truth votes".</summary>
/// <remarks>With <paramref name="By"/>, only the votes that player cast ("for each fellowship vote, the voter chooses a creature they control").</remarks>
public sealed record VoteCount(string Option, Selector By = null) : Quantity;

/// <summary>"It's attacking its owner or a permanent its owner controls".</summary>
public sealed record AttackingItsOwner(Selector Object) : Condition;

/// <summary>"If carnage gets more votes": <paramref name="Option"/> got more votes than each other option in the last vote ("or the vote is tied": at least as many, <paramref name="OrTied"/>).</summary>
public sealed record VoteWon(string Option, bool OrTied = false) : Condition;

/// <summary>Whether a choice was made while casting: "the gift was promised", "evidence was collected".</summary>
public sealed record ChoiceMade(string Choice, Selector Player = null) : Condition;

/// <summary>"That it didn't attack during your last combat", negated: it attacked in the combat before this one of its controller's.</summary>
public sealed record AttackedLastCombat(Selector Object) : Condition;

/// <summary>That a player has paid to ignore this permanent's effect this turn (<see cref="IgnoreThisEffect"/>).</summary>
public sealed record IgnoresThis(Selector Player) : Condition;

/// <summary>"If that creature had to attack this combat": a rule or effect requires it to.</summary>
/// <summary>"If it targets a permanent you control", asked of a spell not yet cast: whether it could be cast with such a target (Game.AsThoughFlash), which it must then have.</summary>
public sealed record WouldTarget(Selector What) : Condition;

public sealed record HadToAttack(Selector Object) : Condition;
/// <summary>"If a modular triggered ability would put …": what is resolving is a modular ability of a permanent that died.</summary>
public sealed record FromModular() : Condition;

/// <summary>"The top card of your library is the chosen kind", of "choose land or nonland".</summary>
public sealed record TopCardIsChosenKind() : Condition;

/// <summary>Whether it is a player's phase or turn: "it's your turn", "it's not an opponent's turn".</summary>
/// <param name="First">"If it's the first combat phase of the turn", "the first upkeep each turn": the first such phase or step of the turn.</param>
public sealed record ItsPhase(PhaseRef Phase, bool Negated = false, bool First = false) : Condition;

/// <summary>Whether an object has keywords: "that creature has infect", "it doesn't have suspend".</summary>
public sealed record HasKeywordsCondition(Selector Object, IReadOnlyList<string> Keywords, bool Negated = false) : Condition;

/// <summary>Whether an object has an ability, the same one however it came by it: "if it doesn't have '…', it gains that ability".</summary>
public sealed record HasAbility(Selector Object, Ability Ability, bool Negated = false) : Condition;

/// <summary>Whether a spell targets something: "if it targets a creature with power 3 or less".</summary>
public sealed record Targets(Selector Spell, Selector Target) : Condition;

/// <summary>Who cast a spell, from where, and when: "you cast it from your hand", "you cast this spell during your main phase".</summary>
public sealed record WasCast(Selector Spell, Selector By, ZoneRef From = null, bool Negated = false, PhaseRef During = null) : Condition;

/// <summary>Whether an object was acted on by an earlier effect on the line: "if a card was milled this way".</summary>
public sealed record WasAffectedThisWay(Selector Object, string Action) : Condition;

/// <summary>Of a card on its way to a graveyard: "it wasn't cycled", that is, isn't being discarded to pay for its own cycling.</summary>
public sealed record WasCycled(bool Negated = false) : Condition;

/// <summary>How a spell was cast: "{this} was kicked", "it wasn't kicked"; with the span "ThisTurn", in this turn ("if her sneak cost was paid this turn").</summary>
public sealed record WasCastWith(Selector Spell, string How, bool Negated = false, bool Twice = false, string Span = null) : Condition;

/// <summary>An object having (or not) counters on it: "it has a depletion counter on it", "there are no charge counters on {this}".</summary>
public sealed record HasCountersCondition(Selector Holder, CounterSpec Counters, bool Negated = false, string Tense = null, IrNode Other = null) : Condition;

/// <summary>A card being in a zone or state: "this card is in your graveyard", "this card is suspended".</summary>
public sealed record IsInZone(Selector Object, ZoneRef Place) : Condition;

/// <summary>"If rasputin started the turn untapped": the permanent was on the battlefield untapped as the turn began (the same object since).</summary>
public sealed record StartedTheTurnUntapped(Selector Object) : Condition;

public sealed record Not(Condition Condition) : Condition;

/// <summary>"Unless you have max speed", "each player who doesn't have max speed": whether a player's speed is 4.</summary>
public sealed record HasMaxSpeed(Selector Player = null) : Condition;

/// <summary>"Medomai can't attack during extra turns": whether the turn being played is an extra one.</summary>
public sealed record ItsAnExtraTurn(bool Negated = false) : Condition;

/// <summary>Something a player does that a trigger watches for: "you gain life", "an opponent draws their second card each turn".</summary>
public sealed record PlayerEvent(Selector Player, string Event, string Timing = null) : Event;

/// <summary>An event about to happen, as a replacement effect's condition: "you would draw a card".</summary>
public sealed record WouldHappen(Selector Subject, Effect What, Condition While = null) : Event;

/// <summary>An effect's happening as an event: "whenever you sacrifice a creature"; <see cref="Timing"/> as a <see cref="PlayerEvent"/>'s ("whenever you discard one or more nonland cards for the first time each turn").</summary>
public sealed record EffectEvent(Effect Effect, string Timing = null) : Event;

/// <summary>Any of several events: "when you cycle this card and when this creature dies".</summary>
public sealed record EitherEvent(IReadOnlyList<Event> Events) : Event;

/// <summary>Two amounts compared: "your devotion to white is less than five".</summary>
public sealed record CompareCount(Quantity Count, Comparison Comparison, Quantity Threshold) : Condition;

/// <summary>How many distinct kinds of an aspect appear among some objects: "card types among cards in your graveyard".</summary>
public sealed record DistinctCount(string Aspect, Selector Among) : Quantity;

/// <summary>"For each {g}{g} spent to cast it": how many times over <paramref name="Per"/> mana of the color was spent on the spell this permanent was.</summary>
public sealed record SpentToCast(string Color, int Per) : Quantity;

/// <summary>An amount named by reference and adjusted: "twice that much life", "that much life plus 1".</summary>
public sealed record Adjusted(Quantity Base, string Factor = null, Quantity Adjustment = null, bool Minus = false) : Quantity;

/// <summary>The greatest (or least) of a characteristic among a group: "the greatest power among creatures you control".</summary>
public sealed record Extreme(string Characteristic, Selector Among, string Which = "Greatest", bool Other = false) : Quantity;

/// <summary>An amount computed from two others: "the number of cards in their hand minus 4".</summary>
public sealed record Arithmetic(Quantity Left, string Operator, Quantity Right) : Quantity;

/// <summary>"Your first, second, or third turn of the game": how many turns of their own a player has begun, this one included.</summary>
public sealed record TurnsTaken(Selector Player = null) : Quantity;

/// <summary>"For each time it has attacked this turn": the declarations of attackers this turn that named the object (the one a static ability is counting for, when none is given).</summary>
public sealed record TimesAttacked(Selector Of = null) : Quantity;

/// <summary>"For each additional {1}{r} you paid": how many times the spell's multikicker of that cost (lowercase symbols) was paid.</summary>
public sealed record TimesKickedWith(string Cost) : Quantity;

/// <summary>"The damage dealt by one of those sorcery spells this turn": of the spells <paramref name="Player"/> cast this turn that
/// match <paramref name="Spells"/>, the damage one of them (its controller's choice) dealt this turn.</summary>
public sealed record DamageDealtByOneSpell(Selector Player, ObjectFilter Spells) : Quantity;

/// <summary>"Unlocked doors among Rooms you control": two for a Room with both doors unlocked, one for a Room with one. With
/// <paramref name="DistinctNames"/>, "different names among unlocked doors of Rooms you control": the doors' names, each counted once.</summary>
public sealed record UnlockedDoors(Selector Rooms, bool DistinctNames = false) : Quantity;

/// <summary>"Where X is your speed": a player's speed, 0 before it starts.</summary>
public sealed record Speed(Selector Player = null) : Quantity;

/// <summary>"For each unspent green mana you have": the mana in a player's pool, of one color or of any.</summary>
public sealed record UnspentMana(Selector Player = null, string Color = null) : Quantity;

/// <summary>A player's devotion to colors: the mana symbols of those colors among permanents they control.</summary>
public sealed record Devotion(IReadOnlyList<string> Colors, Selector Of = null) : Quantity;

/// <summary>A player controlling more or fewer of some permanents than another: "an opponent controls more lands than you".</summary>
public sealed record CompareControl(Selector Player, Selector Objects, string Bound, Selector ComparedTo) : Condition;

/// <summary>A player's hand size: "you have no cards in hand", "that player has seven or more cards in hand".</summary>
public sealed record HandSize(Selector Player, Quantity Size = null, Compared ComparedTo = null, string Verb = null) : Condition;

/// <summary>A state becoming true, as a trigger: "when you control no swamps".</summary>
public sealed record ConditionEvent(Condition Condition) : Event;

/// <summary>Whether a creature is paired (soulbond): "as long as this creature is paired with another creature".</summary>
public sealed record IsPaired(Selector Object, Selector With = null) : Condition;

/// <summary>Damage or life changed over a span, as an amount: "1 damage dealt to you this turn", "1 life they gained".
/// <paramref name="Kind"/> narrows damage: "Combat" or "Noncombat" ("noncombat damage dealt to your opponents this turn").</summary>
public sealed record DamageOrLifeTotal(string Unit, string Change, Selector Player = null, string When = null, Selector By = null, Selector To = null, string Kind = null) : Quantity;

/// <summary>A keyword action as a cost: "waterbend {3}", "sunburst".</summary>
public sealed record KeywordCost(KeywordInstance Keyword) : Cost;

/// <summary>How many times this ability has resolved this turn: "this is the third time this ability has resolved this turn".</summary>
public sealed record AbilityResolvedNthTime(string Ordinal) : Condition;

/// <summary>Whether the objects exist: "there are five or more other creatures on the battlefield", "there are no creatures on the battlefield".</summary>
public sealed record ThereAre(Selector Objects) : Condition;

/// <summary>A pawprint cost: "{p}{p} — …".</summary>
public sealed record PawprintCost(int Count) : Cost;

/// <summary>How much mana - all of it, mana of a color or of snow ("{s}"), or mana from a kind of source ("mana from a cave") - was spent to cast a spell, as an amount.</summary>
public sealed record AmountOfManaSpent(Selector For, string Kind = null, Selector From = null) : Quantity;

/// <summary>A cost of any amount, the payer's choice: "pay any amount of mana", "pay any amount of life". Most: "the amount you pay can't be more than …".</summary>
public sealed record PayAnyAmount(string Resource, Quantity Most = null, string Symbol = null) : Cost;

/// <summary>Energy in a counted amount: "pay an amount of {e} equal to that permanent's mana value".</summary>
public sealed record PayEnergy(Quantity Amount) : Cost;

/// <summary>A circumstance of a draw, as a replacement's condition: "except the first one you draw in each of your draw steps".</summary>
public sealed record DrawCircumstance(string Kind) : Condition;

/// <summary>Whether it's day, night, or neither.</summary>
public sealed record DayNight(string State) : Condition;

/// <summary>"Black is the most common color among all permanents or is tied for most common".</summary>
/// <remarks>Color "Chosen" is the color chosen for the source; Among narrows the permanents counted ("among nontoken permanents the
/// chosen player controls"); Untied asks that no other color be tied for most common.</remarks>
public sealed record MostCommonColor(string Color, Selector Among = null, bool Untied = false) : Condition;

/// <summary>"It shares a color with the most common color among all permanents or a color tied for most common."</summary>
public sealed record SharesMostCommonColor(Selector Object) : Condition;

/// <summary>"If two or more creatures are tied for least power": said before the choice among them, which is made where the one with the least is picked.</summary>
public sealed record TiedForExtreme(string Which, string Characteristic = null) : Condition;
