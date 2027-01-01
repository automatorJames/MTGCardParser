using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>"You may sacrifice X Foods. When you do, up to X target attacking creatures …": an X its player chooses as they do it, where nothing says what it is.</summary>
static class ChosenX
{
    /// <summary>The most an offer's X may be: as many as there are to sacrifice, tap or reveal, or all the evidence there is. Null where the offer has no X of its own.</summary>
    public static int? Most(Effect offered, EffectContext ctx, PlayerId chooser)
    {
        int All(ObjectSelector of, Func<GameObject, bool> fits) => Resolver.Objects(of with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx with { Controller = chooser })
            .Select(ctx.State.Object).Count(x => x is not null && fits(x));
        return offered switch
        {
            Sacrifice { Player: null or PlayerSelector { Kind: PlayerKind.You }, Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } given } =>
                All(given, x => x.Controller == chooser && !Characteristics.Of(ctx.State, x).Cant("BeSacrificed")),
            Tap { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable } tapped } => All(tapped, x => !x.Tapped),
            Reveal { What: ObjectSelector { Quantifier: Quantifier.Count, Count: Variable, Filter.Zone.Zone: nameof(Zone.Hand) } shown } => All(shown, _ => true),
            _ when IsEvidence(offered) => new CollectEvidence(0) is var evidence ? Game.EvidenceTotal(evidence, Game.EvidenceCards(evidence, chooser, ctx.Source, ctx)) : 0,
            _ => null,
        };
    }

    /// <summary>"You may collect evidence X": one may collect evidence 0 too, which is doing it.</summary>
    public static bool IsEvidence(Effect offered) => offered is KeywordAction { Actions: [{ Keyword: "CollectEvidence", Amount: Variable }] };
}
