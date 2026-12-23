using System.Globalization;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>Which cards, whose and when: cards of any of several sorts, what an opponent undid this turn, whom a spell can't be cast at.</summary>
public partial class Lowerer
{
    void RegisterNarrowings()
    {
        // "Cards … that are instant cards, are sorcery cards, and/or have an adventure."
        Rule<G.ThatAreOfSorts>((g, ctx) => new QualifierChoice([.. g.Sorts.Items.Select(x => x == G.CardSort.Adventure ? Q("Adventure", nameof(G.PermanentSubtype)) : Q(x.ToString(), nameof(G.CardType)))], Connective.Or));
        Rule<G.CantTargetAsCast>((g, ctx) => new StaticAbility(new CastTargetRestriction(new ObjectFilter(Qualifiers: [Q(g.State == G.TapWord.Untapped ? "Tapped" : "Untapped", "TapState")]))));
        Rule<G.CountsAsCardNamed>((g, ctx) => new StaticAbility(new CountsAsNamed(CultureInfo.InvariantCulture.TextInfo.ToTitleCase((ctx.TextOf(g) ?? "")[((ctx.TextOf(g) ?? "").LastIndexOf(" named ", StringComparison.Ordinal) + 7)..]))));
        Rule<G.UndoneByOpponent>((g, ctx) =>
        {
            var byOpponent = new Controlled(new PlayerSelector(PlayerKind.AnyOpponent));
            return g.What.GetResolvedValue() switch
            {
                G.SpellYouCastThisTurn spell => new Happened(new ObjectEvent(new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: spell.Qualifiers) with { Kinds = [Kind(ObjectKind.Spell)] }),
                    [g.Done.ToString()], UnderControlOf: _you, ByController: byOpponent), nameof(G.TurnSpan.ThisTurn)),
                G.PermanentOfYours permanent => new Happened(new ObjectEvent(new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: permanent.Kind, qualifiers: permanent.Qualifiers) with { Controller = new Controlled(_you) }),
                    [g.Done.ToString()], ByController: byOpponent), nameof(G.TurnSpan.ThisTurn)),
                _ => Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.UndoneByOpponent)),
            };
        });
        Rule<G.DealtDamageByMany>((g, ctx) => new Happened(new ObjectEvent(
            new ObjectSelector(Quantifier.Count, FilterOf(ctx, kinds: g.Sources), new Bound(QuantityOf(g.Count), Comparison.GreaterOrEqual)), ["SourceDealtDamageToYou"]), g.Turn.ToString()));
        Rule<G.CardsPutIntoTheirGraveyard>((g, ctx) => new Happened(new ObjectEvent(
            new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef("Graveyard", new PlayerSelector(PlayerKind.AnyOpponent))), new Bound(QuantityOf(g.Count), Comparison.GreaterOrEqual)),
            ["PutIntoZone"]), g.Turn.ToString()));
    }
}
