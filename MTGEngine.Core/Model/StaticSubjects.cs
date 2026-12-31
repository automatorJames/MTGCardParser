using System.Collections.Immutable;
using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// What a line's static abilities are about, where another part of the line says it: "each untapped creature you control gets
/// +0/+2 as long as it's not attacking", "basic lands each player controls have shroud as long as that player controls three or
/// fewer lands", "creatures you control of the chosen type get +1/+1. As long as …, they also have vigilance". The condition of a
/// static is judged once, for its source, so what it asks of each of the objects is made part of what those objects are.
/// </summary>
static class StaticSubjects
{
    internal static IEnumerable<Ability> Read(IReadOnlyList<Ability> line) =>
        line.SelectMany<Ability, Ability>(x => x is StaticAbility stated ? PerPlayer(PerObject(ThatCard(OfItsOwnKind(Named(stated, line))))) : [x]);

    /// <summary>"They also have vigilance": those the static before it in the line is about.</summary>
    static StaticAbility Named(StaticAbility stated, IReadOnlyList<Ability> line) =>
        stated.Effect is Pump { Objects: Reference { Binding: { } named } } pump
        && line.OfType<StaticAbility>().Select(x => x.Effect).OfType<Pump>().Select(x => x.Objects).OfType<ObjectSelector>().FirstOrDefault(x => x.Binding == named && x.Quantifier is Quantifier.All or Quantifier.Each) is { } before
            ? stated with { Effect = pump with { Objects = before } } : stated;

    /// <summary>"Each vehicle you control gets +1/+1 as long as it's a creature": each that is one.</summary>
    static StaticAbility PerObject(StaticAbility stated)
    {
        if (stated.Effect is not Pump { Objects: ObjectSelector { Quantifier: Quantifier.Each, Filter: { } filter } each } pump)
            return stated;
        var asked = stated.While switch
        {
            ObjectIs { Object: Reference it, Aspects: [var aspect], Negated: var not } when IsEach(it) => new Qualifier(aspect.Value, not, aspect.Vocabulary),
            IsKind { Object: Reference it, Kinds: [var kind], Qualified: null, Negated: var not } when IsEach(it) => new Qualifier(kind.Value, not, kind.Vocabulary),
            _ => null,
        };
        return asked is null ? stated
            : new StaticAbility(pump with { Objects = each with { Filter = filter with { Qualifiers = [.. filter.Qualifiers ?? [], asked] } } });

        bool IsEach(Reference it) => it.Binding is { } bound ? bound == each.Binding : it.Text is "it" or "it's";
    }

    /// <summary>"Basic lands each player controls have shroud as long as that player controls three or fewer lands": yours while you do, an opponent's while they do.</summary>
    static IEnumerable<StaticAbility> PerPlayer(StaticAbility stated)
    {
        if (stated is not { While: Controls { Player: Reference { Binding: null, Text: "that player" } } controls,
            Effect: Pump { Objects: ObjectSelector { Filter: { Controller: { Player: PlayerSelector { Kind: PlayerKind.EachPlayer } } whose } filter } objects } pump })
            return [stated];
        return new[] { PlayerKind.You, PlayerKind.EachOpponent }.Select(x => new PlayerSelector(x))
            .Select(x => new StaticAbility(pump with { Objects = objects with { Filter = filter with { Controller = whose with { Player = x } } } }, controls with { Player = x }));
    }

    /// <summary>"As long as the top card of your library is a creature card, creatures you control that share a color with that card get +1/+1": the card the condition asks about.</summary>
    static StaticAbility ThatCard(StaticAbility stated) =>
        stated.While is IsKind { Object: ObjectSelector asked }
            ? stated with { Effect = (Effect)SelfReferenceRepair.Rewrite(stated.Effect, x => x is SharesCharacteristic { With: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null, Qualifiers: null, With: null } } } shares ? shares with { With = asked } : x) }
            : stated;

    /// <summary>"Artifact creatures and Heroes you control": the Heroes needn't be artifacts (Filters.Alternatives).</summary>
    static StaticAbility OfItsOwnKind(StaticAbility stated) =>
        stated.Effect is Pump { Objects: ObjectSelector { Filter: { With: null, Qualifiers: [{ Vocabulary: "CardType", Negated: false }], Kinds: [{ Value: "Creature" }, { Vocabulary: "CreatureType" }, ..] kinds } filter } objects } pump
            ? stated with { Effect = pump with { Objects = objects with { Filter = filter with { Kinds = null, With = [.. kinds.Select(x => new QualifiedKind(x, []))] } } } }
            : stated;
}
