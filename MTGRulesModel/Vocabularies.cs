namespace MTGRulesIR.Model;

/// <summary>Where in an ordered zone: "the top card of your library", "second from the top".</summary>
public enum Position { Top, Bottom, TopOrBottom, Second, Third, SecondFromTheTopOrBottom }

/// <summary>Objects an earlier effect on the line acted on: "the exiled card" as "exiled this way".</summary>
public enum AffectedThisWay { ExiledThisWay, RevealedThisWay, DestroyedThisWay, DiscardedThisWay, SacrificedThisWay, TappedThisWay, PutIntoAGraveyardThisWay, ReturnedThisWay, MilledThisWay, RemovedThisWay, CastThisWay }

/// <summary>Where an exiled card goes instead of its usual destination: "exile it instead of putting it anywhere else".</summary>
public enum ExileManner { InsteadOfAnywhereElse }

/// <summary>How objects came to be the ones meant: found by a search, left over from a choice, acted on earlier.</summary>
public enum Provenance { Found, TheRest, Chosen }

/// <summary>A qualifier setting objects apart from others on the line: "another", "named {this}", "or tied".</summary>
public enum Distinction { Other, NamedThis, OrTied, BeyondTheFirst, NotOnTheBattlefield, WouldDestroyLandYouControl }

/// <summary>How a choice is made: "at random".</summary>
public enum Manner { AtRandom }

/// <summary>Damage the objects were dealt: "dealt damage this turn", "dealt damage this way".</summary>
public enum DamageHistory { DealtDamageThisTurn, DealtDamageThisWay }

/// <summary>The game's zones.</summary>
public enum Zone { Battlefield, Hand, Library, Graveyard, Exile, Stack, Command, OutsideTheGame }

/// <summary>How two amounts compare.</summary>
/// <remarks><see cref="Odd"/> and <see cref="Even"/>: "if it has an odd number of counters on it", "if the number of permanents is even" (the threshold isn't read); <see cref="Prime"/>: "a prime number of lands" (likewise).</remarks>
public enum Comparison { Equal, Less, LessOrEqual, Greater, GreaterOrEqual, Odd, Even, Prime }

/// <summary>What a companion asks of a starting deck beyond its single cards: each a different name, one card type they all share, no mana symbol twice in one cost, twenty cards more than the minimum.</summary>
public enum DeckCondition { DifferentNames, SharedCardType, NoManaSymbolTwice, TwentyMoreThanTheMinimum }

/// <summary>Kinds of object the lowering names itself, beside the grammar's card types: "card", "spell", "counter", "any target".</summary>
/// <remarks><see cref="Effect"/>: "if an effect would put one or more counters …", the subject of an event done by an effect (not as a cost).</remarks>
public enum ObjectKind { Card, Spell, Any, Counter, Token, Permanent, Player, CardName, ManaSpent, Source, Ability, Cost, Door, Pile, Target, Copy, Damage, Effect }

/// <summary>Events the lowering names beyond the turn's: the last counter being removed.</summary>
public enum EventKind { LastCounterRemoved, UnlockThisDoor, ClassBecomesLevel, Expend, DayNightChanged, RingTemptsYou, RingBearerChosen, YouBecomeTheMonarch, PlayersFinishVoting, FinalChapterTriggers, FinalChapterResolves }

/// <summary>Choices made while casting that the grammar names only in text: tribute not paid.</summary>
public enum ChoiceWord { TributeNotPaid, RevealedCard }

/// <summary>Circumstances of a draw a replacement names: all but the first draw of each draw step.</summary>
public enum DrawCircumstanceKind { ExceptFirstDraw }

/// <summary>Ways mana may be chosen beyond the grammar's: any combination of colors.</summary>
/// <summary>Keyword actions the grammar names only in text, as keywords.</summary>
public enum KeywordWord { Behold }

/// <summary>What kind of ability an ability selector picks out.</summary>
public enum AbilityCategory { Activated, Triggered, Static, Mana, Loyalty }

public enum ManaChoiceKind { AnyCombination, AnyTypeCouldProduce, AnyTypeProduced, AnyColorCouldProduce, AnyColorProduced, AnyColorAmong }

/// <summary>What mana may be spent to do, beyond playing and casting.</summary>
public enum UseVerb { Activate, PayKeywordCost, TurnFaceUp, UnlockDoor }

/// <summary>A span an event is looked for in beyond the turn: "this way", by an earlier effect on the line.</summary>
public enum EventSpan { ThisWay, ThisCombat, LastTurn }

/// <summary>What an extreme among players measures: how many of the objects each has ("the number of lands controlled by the player who controls the fewest").</summary>
public enum PlayerTally { Count }

/// <summary>Which end of a range: the greatest or the least.</summary>
public enum ExtremeKind { Greatest, Least }

/// <summary>Amounts named rather than counted, beyond the grammar's quantity words: "those" cards named earlier.</summary>
public enum SpecialAmount { Those, ThatMuch, TimesKicked, TheDifference }

/// <summary>Counter counts the grammar names only in text: the nth counter of a kind put on a permanent.</summary>
public enum CounterPrefixWord { Nth }

/// <summary>When an activated ability may be activated.</summary>
public enum TimingKind { SorcerySpeed, InstantSpeed, OnceEachTurn, Once, During, Before, If, AnyPlayer, TimesEachTurn, DoneOnceEachTurn }

/// <summary>Events of an object the lowering names beyond the grammar's permanent events: being cast, becoming a target.</summary>
/// <summary>"PutThere" is a card arriving in the zone it is in now ("cards in your graveyard that were put there this turn").</summary>
public enum ObjectEventKind { Cast, BecomesTarget, EntersOrTransforms, Transforms, CountersPut, CountersRemoved, Discarded, PutThere, PutThereFromTheBattlefield, PutIntoZone, PutIntoZoneFromTheBattlefield, BecomesAttached, BecomesUnattached, AttackedOrBlocked, Blocked, ControlLost }

/// <summary>Amounts an earlier effect produced that the grammar names only in text: excess damage.</summary>
public enum ThisWayAmountKind { ExcessDamage, ManaPaid }

/// <summary>Things that happen to a player that the grammar names only in text: being dealt damage.</summary>
public enum PlayerEventWord { IsDealtDamage }

/// <summary>When something was controlled, beyond the grammar's tenses: "if you controlled a mount as you cast this spell".</summary>
public enum ControlledWhen { AsCast }

/// <summary>What something can't be the target of, or can't be done to it: countered, copied, targeted by spells or abilities.</summary>
public enum TargetingBy { Countered, Copied, SpellsOrAbilities, Spells, Abilities }

/// <summary>Modifiers of a combat restriction: "except by …", "alone".</summary>
public enum CombatModifier { Except, Alone }

/// <summary>How creatures stand to one another in combat.</summary>
public enum CombatRelation { BlockingOrBlockedBy, Blocking, BlockedBy, Attacking }

/// <summary>States a permanent may enter the battlefield in beyond tapped: transformed, attacking, face down.</summary>
public enum ZoneEntryState { Transformed, Attacking, FaceDown }

/// <summary>Having something, now or earlier: "has", "had".</summary>
public enum Possession { Has, Had }

/// <summary>Two or more joined: "and", "or", "and/or".</summary>
public enum Connective { And, Or, AndOr }

/// <summary>A characteristic a player chooses: "a color of your choice", "the creature type of your choice".</summary>
public enum ChosenCharacteristic { ColorOfYourChoice, BasicLandTypeOfYourChoice, CreatureTypeOfYourChoice, ColorOrColorsOfYourChoice, Name }

/// <summary>Words about a card that are neither type nor color: "nonbasic", "token".</summary>
public enum CardAspectWord { Nonbasic, Token, AllCreatureTypes }
