using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// The standard evaluation terms. The weights are fitted (evalcheck, 2026-12-02): logistic regression on who won 2,000
/// heuristic-agent games of coherent corpus decks, from both players' sides, rescaled so a creature's value weighs 1.
/// Searching with them beat searching with the earlier hand-set weights (all 1, mana sources 0.6) 182 to 114 over 300
/// games. Poison and Resources are too rare in those games to fit and keep their hand-set 1. A term for a new resource or mechanic is one more entry here. Each value is zero where a player stands at
/// the start of a game (no permanents, starting life), so a side's weight scales what that side gained or lost.
/// </summary>
public static class EvaluationTerms
{
    public static IReadOnlyList<EvaluationTerm> Standard { get; } =
    [
        new("Life", 1.73, (board, p) => LifeValue(board.State.Player(p).Life) - LifeValue(board.State.StartingLife),
            "Life against the starting life (zero at the start, negative below it), with diminishing returns: about 0.1 card a point at 20, 0.6 at 5. Losing the game is handled apart. Measured from the start so that weighing one side more weighs that side's losses more."),
        new("Poison", 1, (board, p) => -PoisonCost(board.State.Player(p).Poison),
            "Poison counters, worse as they near ten."),
        new("Hand", 0.77, (board, p) => HandValue(board.State.Player(p).Hand.Count) + board.Playable(p),
            "Cards in hand, the unit of the scale; past seven each counts half (they'll be discarded or sit uncast)."),
        new("Library", 2.75, (board, p) => -(board.Dwindling ? DwindlingCost(board.State.Player(p).Library.Count) : DeckingCost(board.State.Player(p).Library.Count)),
            "Running out of cards to draw: nothing until fewer than five are left."),
        new("ManaSources", 1.16, (board, p) => ManaValue(board.Permanents(p).Count(x => IsManaSource(x.Object, x.Traits))),
            "Lands and other permanents that make mana, with diminishing returns past six."),
        new("Creatures", 1, (board, p) => board.Creatures(p).Sum(x => (CreatureValue(x.Object, x.Traits) + board.Unseen(x.Object)) * board.Share(x)) + board.Permanents(p).Sum(board.Arriving),
            "Each creature by its current power and toughness, its keywords (evasion counting with its power) and its other abilities."),
        new("Planeswalkers", 0.57, (board, p) => board.Permanents(p).Where(x => x.Traits.Types.Contains("Planeswalker")).Sum(x => 1 + 0.3 * x.Object.CountersOf("loyalty")),
            "Each planeswalker, more with more loyalty."),
        new("OtherPermanents", 0.36, (board, p) => board.Permanents(p).Where(x => IsOtherPermanent(x.Traits) && board.Arriving(x) == 0).Sum(x => OtherPermanent(x.Object.Card)),
            "Artifacts, enchantments and battles that aren't creatures or lands, by mana value as a stand-in for what they do."),
        new("Clock", 3.68, (board, p) => ClockValue(board, p),
            "How soon the player's creatures could kill the opponent if unblocked: two for one turn, one for two, half for four."),
        new("Resources", 1, (board, p) => ResourceValue(board.State.Player(p)),
            "Energy, speed, dungeon progress and the city's blessing."),
        new("LandsInHand", -0.8, (board, p) => ExtraLands(board.State, p),
            "Land cards in hand once four lands are in play: a flooded hand counts less than one of spells (Hand counts every card alike). At −0.8 (a land card past the fourth in play worth about 0.77 − 0.8, nothing): searching with it beat the search without 58 changed games to 45 over two paired seeds (2026-12-04)."),
    ];

    /// <summary>10·(1 − e^(−life/8)): a point of life is worth more the less there is.</summary>
    public static double LifeValue(int life) => life <= 0 ? 0 : 10 * (1 - Math.Exp(-life / 8.0));

    public static double PoisonCost(int poison) => poison <= 0 ? 0 : 10 * Math.Pow(Math.Min(poison, 10) / 10.0, 2);

    public static double HandValue(int cards) => cards <= 7 ? cards : 7 + 0.5 * (cards - 7);

    public static double DeckingCost(int library) => library >= 5 ? 0 : 2 * (5 - library);

    /// <summary>
    /// <see cref="DeckingCost"/>, and before the last five cards the chance that the game is still going when they are drawn: with fourteen left
    /// a tenth of a card, with ten a third, with six one and a half. (A bot that filled its graveyard turn after turn went from fourteen cards
    /// to none in six turns, ahead on life, and lost to it; the four a spell put there had cost nothing.)
    /// </summary>
    public static double DwindlingCost(int library) => Math.Max(DeckingCost(library), 10 * Math.Exp(-library / 3.0));

    public static double ManaValue(int sources) => sources <= 6 ? sources : 6 + 0.25 * (sources - 6);

    public static bool IsManaSource(GameObject obj, Characteristics traits) =>
        traits.Types.Contains("Land") || traits.Abilities.Any(a => a is ActivatedAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is AddMana));

    /// <summary>What an artifact or enchantment that is no creature counts, before the term's weight.</summary>
    public static double OtherPermanent(CardDefinition card) => 0.5 + 0.25 * card.ManaCost.ManaValue;

    static bool IsOtherPermanent(Characteristics traits) =>
        !traits.IsCreature && !traits.Types.Contains("Land") && !traits.Types.Contains("Planeswalker");

    /// <summary>
    /// A creature's worth: 0.4 + 0.3·power + 0.2·toughness (toughness less damage marked), then its keywords, evasion
    /// and damage-dealing ones scaled by its power (a 1/1 flier isn't much of a threat; a 6/6 one is), and its other
    /// abilities a little each. A 2/2 is about 1.4 cards, a 5/5 flier about 3.9.
    /// </summary>
    public static double CreatureValue(GameObject obj, Characteristics traits)
    {
        var power = Math.Max(0, traits.Power);
        var toughness = Math.Max(0, traits.Toughness - obj.Damage);
        var value = 0.4 + 0.3 * power + 0.2 * toughness;

        bool Has(string keyword) => traits.HasKeyword(keyword);
        if (Has("Flying"))
            value += 0.15 * power + 0.2;
        if (Has("Unblockable") || Has("CantBeBlocked") || Has("Shadow") || Has("Horsemanship"))
            value += 0.25 * power;
        else if (Has("Fear") || Has("Intimidate") || Has("Skulk") || Has("Menace"))
            value += 0.1 * power;
        if (Has("Trample"))
            value += 0.05 * power;
        if (Has("DoubleStrike"))
            value += 0.3 * power + 0.2;
        else if (Has("FirstStrike"))
            value += 0.1 * power + 0.15;
        if (Has("Lifelink"))
            value += 0.15 * power;
        if (Has("Infect") || Has("Wither"))
            value += 0.1 * power;
        if (Has("Deathtouch"))
            value += 0.5;
        if (Has("Indestructible"))
            value += 0.8;
        if (Has("Hexproof"))
            value += 0.4;
        else if (Has("Shroud"))
            value += 0.3;
        if (Has("Protection"))
            value += 0.3;
        if (Has("Ward"))
            value += 0.2;
        if (Has("Vigilance"))
            value += 0.1;
        if (Has("Reach"))
            value += 0.1;
        if (Has("Defender") || traits.Cant("Attack"))
            value -= 0.25 * power;

        // Abilities beyond keywords: something it can do or that happens, worth a little each (at most a card's worth).
        var abilities = traits.LostAbilities ? 0 : traits.Abilities.Count(a => a is ActivatedAbility or TriggeredAbility or StaticAbility);
        value += Math.Min(1, 0.2 * abilities);
        return value;
    }

    /// <summary>2 / turns to kill: the player's attacking power (creatures that can attack) against the opponents' lowest life.</summary>
    /// <summary>
    /// What is left of the clock's weight where it counts only what gets past the blockers. Of 1,201 decisions with every plan played to the
    /// end, a clock of 1 so counted orders the plans best (.705 against .675 with the plain one of 3.68; no clock at all, .701).
    /// </summary>
    const double ThroughShare = 1 / 3.68;

    static double ClockValue(BoardView board, PlayerId player)
    {
        var opponents = board.Opponents(player);
        if (opponents.Count == 0)
            return 0;
        var life = opponents.Min(x => Math.Max(1, board.State.Player(x).Life));
        var attackers = board.Creatures(player)
            .Where(x => !x.Traits.HasKeyword("Defender") && !x.Traits.Cant("Attack") && board.Share(x) >= Standing.HeldDown);
        if (board.Through)
            return board.Reaching(player, opponents.MinBy(x => board.State.Player(x).Life), attackers) is > 0 and var reaching ? ThroughShare * 2 / Math.Ceiling(life / reaching) : 0;
        var power = attackers.Sum(x => Math.Max(0, x.Traits.Power) * (x.Traits.HasKeyword("DoubleStrike") ? 2 : 1));
        if (power == 0)
            return 0;
        var turns = Math.Ceiling(life / (double)power);
        return 2 / turns;
    }

    static double ExtraLands(GameState state, PlayerId player) =>
        state.Battlefield.Count(x => x.Controller == player && x.Card.IsLand) < 4 ? 0
            : state.Player(player).Hand.Count(id => state.Object(id) is { Card.IsLand: true });

    static double ResourceValue(PlayerState player) =>
        0.1 * player.Energy + 0.2 * player.Speed + 0.2 * player.DungeonRoom + 1.0 * player.DungeonsCompleted + (player.CitysBlessing ? 0.5 : 0);
}
