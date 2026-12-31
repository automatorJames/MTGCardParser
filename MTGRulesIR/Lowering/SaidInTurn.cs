using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What a sentence says of each in turn, of the other case or of the one it has named, and had been read as said once, always or of nothing:
/// "exile an instant or sorcery card from each graveyard" is one of each player's (Summon: Esper Valigarmanda, King Narfi's Betrayal);
/// "otherwise, scry 2, then draw two cards" does both only otherwise (Behold the Unspeakable); "for each nonland card exiled this way, put … on
/// that card. If it doesn't have suspend, it gains suspend" asks each (The Parting of the Ways); "you may put the exiled card onto the battlefield
/// if it's a creature card" asks about the exiled card (The Creation of Avacyn); and in "if this spell was cast from a graveyard, exile it", "it"
/// is the spell, whatever was done before (Esper Origins).
/// </summary>
public static class SaidInTurn
{
    static readonly Regex _eachGraveyard = new(@"\bfrom each (player's )?graveyard\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex _exiledIfIts = new(@"\bthe exiled card [^.""]*\bif it's an? ", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex _exileThisSpell = new(@"\bif this spell was cast from [^.,]+, exile it\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text ??= "";
        var graveyards = _eachGraveyard.IsMatch(text);
        var exiled = _exiledIfIts.IsMatch(text);
        var spell = _exileThisSpell.IsMatch(text);
        return abilities.Select(ability =>
        {
            var exiledCard = exiled ? NodeWalker.Nodes(ability).OfType<ObjectSelector>().FirstOrDefault(x => x.Filter?.With?.Any(w => w is Related { Relation: Relation.ExiledWith }) == true) : null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                Exile { Objects: ObjectSelector { Quantifier: Quantifier.Any, Filter.Zone: { Zone: "Graveyard", Owner: PlayerSelector { Kind: PlayerKind.EachPlayer } } } } exile when graveyards => OfEachPlayer(exile),
                Optional { Effect: ForEachOf { Effect: Exile each } turns } may when graveyards => turns with { Effect = may with { Effect = each } },
                Sequence { Steps: { Count: > 1 } both } sequence when both[0] is Otherwise otherwise && !both.Skip(1).Any(x => x is Otherwise) => otherwise with { Effect = sequence with { Steps = [otherwise.Effect, .. both.Skip(1)] } },
                Sequence { Steps: { Count: > 1 } steps } sequence when AskedOfEach(steps) is { } joined => joined.Count == 1 ? joined[0] : sequence with { Steps = joined },
                Reference { Binding: null, Text: "it" or "it's" or "its" } when exiledCard is not null => exiledCard,
                Conditional { If: WasCast { Spell: Self } } cast when spell => cast with { Then = (Effect)SelfReferenceRepair.Rewrite(cast.Then, x => x is Reference { Binding: null, Text: "it" or "its" } ? new Self() : x) },
                _ => node,
            });
        }).ToList();
    }

    static ForEachOf OfEachPlayer(Exile exile)
    {
        var cards = (ObjectSelector)exile.Objects;
        var theirs = cards with { Filter = cards.Filter with { Zone = cards.Filter.Zone with { Owner = new PlayerSelector(PlayerKind.ThatPlayer) } } };
        return new ForEachOf(exile with { Objects = theirs }, new CountOf(new ObjectSelector(Quantifier.Each, new ObjectFilter([new Term(nameof(ObjectKind.Player), nameof(ObjectKind))]))));
    }

    /// <summary>The steps with an "if it has no …, it gains …" taken into the "for each card …" before it.</summary>
    static List<Effect> AskedOfEach(IReadOnlyList<Effect> steps)
    {
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is Conditional { If: HasKeywordsCondition { Object: Reference { Binding: null } } } asked
                && steps[i - 1] is ForEachOf { Effect: PutCounters { Objects: ObjectSelector { Quantifier: Quantifier.Those } } put, Count: CountOf { Of: ObjectSelector } } each)
                return [.. steps.Take(i - 1), each with { Effect = new Sequence([put, asked]) }, .. steps.Skip(i + 1)];
        return null;
    }
}
