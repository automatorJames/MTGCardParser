using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>What a deck sets out to do, read from its cards' rules (never from its name), so any deck gets one.</summary>
public enum DeckKind
{
    /// <summary>Cheap creatures, attacking early.</summary>
    Aggro,
    /// <summary>Creatures and answers in balance.</summary>
    Midrange,
    /// <summary>Counterspells, removal and card draw, few creatures.</summary>
    Control,
    /// <summary>Puts big creatures into the graveyard and returns them.</summary>
    Reanimator,
    /// <summary>Many spells in one turn: storm, cost reducers.</summary>
    Combo,
    /// <summary>Mana creatures and engines that build to a big turn.</summary>
    Ramp,
}

/// <summary>
/// A deck's profile: counts of what its cards do, from the rules IR, and the <see cref="DeckKind"/> they add up to.
/// Shares are of the deck's nonland cards. Meant for tuning the bot by kind of deck and as features of a learned
/// evaluation; <see cref="Of"/> is cheap enough to call once per game.
/// </summary>
public sealed record DeckProfile(
    int Lands,
    int Spells,
    double Creatures,
    double ManaValue,
    double Cheap,
    double Counters,
    double Removal,
    double Sweepers,
    double CardFlow,
    int Reanimation,
    int Fatties,
    int Storm,
    int Reducers,
    int Graveyard,
    int ManaCreatures,
    DeckKind Kind)
{
    /// <summary>Counters, removal, sweepers and card flow together: how much of the deck answers or digs rather than threatens.</summary>
    public double Interaction => Counters + Removal + Sweepers + CardFlow;

    public static DeckProfile Of(IReadOnlyCollection<CardDefinition> cards)
    {
        var spells = cards.Where(x => !x.IsLand).ToList();
        double Share(Func<CardDefinition, bool> test) => spells.Count == 0 ? 0 : spells.Count(test) / (double)spells.Count;
        double ShareOf(Role role) => Share(x => CardRoles.Of(x) == role);
        var reanimation = spells.Count(CardRoles.Reanimates);
        var fatties = spells.Count(x => x.IsCreature && x.ManaCost.ManaValue >= 6);
        var storm = spells.Count(x => x.Keywords.Contains("Storm"));
        var reducers = spells.Count(ReducesCosts);
        var graveyard = spells.Count(x => x.Keywords.Overlaps(_graveyardWords));
        var manaCreatures = spells.Count(x => x.IsCreature && x.Abilities.OfType<ActivatedAbility>().Any(a => NodeWalker.Nodes(a.Effect).Any(n => n is AddMana)));
        var creatures = Share(x => x.IsCreature);
        var (counters, removal, sweepers, flow) = (ShareOf(Role.Counter), ShareOf(Role.Removal), ShareOf(Role.Sweeper), ShareOf(Role.CardFlow));
        var manaValue = spells.Count == 0 ? 0 : spells.Average(x => x.ManaCost.ManaValue);
        var cheap = Share(x => x.ManaCost.ManaValue <= 2);
        var kind =
            storm >= 3 || storm >= 1 && reducers >= 4 ? DeckKind.Combo
            : reanimation >= 4 && fatties >= 2 ? DeckKind.Reanimator
            : manaCreatures >= 8 ? DeckKind.Ramp
            // Burn: few creatures but almost every spell cheap, the removal aimed at the opponent's face as much as at creatures.
            : cheap >= 0.75 && manaValue <= 2.0 ? DeckKind.Aggro
            : creatures <= 0.3 && counters + removal + sweepers + flow >= 0.25 ? DeckKind.Control
            : creatures >= 0.45 && manaValue <= 2.4 || creatures >= 0.85 ? DeckKind.Aggro
            : DeckKind.Midrange;
        return new(cards.Count - spells.Count, spells.Count, creatures, manaValue, cheap, counters, removal, sweepers, flow,
            reanimation, fatties, storm, reducers, graveyard, manaCreatures, kind);
    }

    static readonly HashSet<string> _graveyardWords = ["Flashback", "Madness", "Threshold", "Unearth", "Retrace", "Dredge"];

    /// <summary>A static ability making spells (or some spells) cost less to cast: Helm of Awakening, Sapphire Medallion.</summary>
    static bool ReducesCosts(CardDefinition card) =>
        card.Abilities.OfType<StaticAbility>().Any(x => x.Effect is CostModification { Change: "Less" });
}
