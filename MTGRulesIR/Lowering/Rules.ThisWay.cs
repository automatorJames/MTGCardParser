namespace MTGRulesIR.Lowering;

/// <summary>What an earlier step did, counted: cards drawn, spells countered, permanents that were a player's; and what a group leaves out.</summary>
public sealed partial class Lowerer
{
    void RegisterThisWay()
    {
        // "Creatures they controlled that were destroyed this way": theirs as they last were on the battlefield.
        Rule<G.ControlledWhenAffected>((g, ctx) =>
        {
            var filter = FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers);
            var did = g.Action == G.ThisWayAction.PutIntoAGraveyard ? G.ThisWayAction.Destroyed : g.Action;
            return new ObjectSelector(Quantifier.Those, filter with
            {
                Qualifiers = [.. filter.Qualifiers ?? [], Q(did + "ThisWay", "AffectedThisWay")],
                Controller = new Controlled(new PlayerSelector(g.Player == G.YouOrThey.You ? PlayerKind.You : PlayerKind.ThatPlayer)),
            });
        });
        // Cards drawn are in a hand among others, so it is the number drawn that counts.
        Rule<G.CardsDrawnThisWay>((g, ctx) => new Special("ThatMany"));
        Rule<G.SpellsCounteredThisWay>((g, ctx) =>
            new CountOf(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Spell)], Qualifiers: [Q("CounteredThisWay", "AffectedThisWay")]))));
        Rule<G.NextSpellHasFlash>((g, ctx) =>
            new CastAsThoughFlash(
                new ObjectSelector(Quantifier.Count, FilterOf(ctx, qualifiers: (g.Spell.GetResolvedValue() as G.QualifiedSpellNoun)?.Qualifiers, narrowing: [g.Chosen]) with
                {
                    Kinds = [Kind(ObjectKind.Spell)],
                    Controller = new Controlled(new PlayerSelector(PlayerKind.You)),
                }, Count: new Fixed(1)),
                new ThisTurn()));
        Rule<G.XIsAtMost>((g, ctx) =>
            new StaticAbility(new LetVariable(new Sequence([]), "X", new Bound(LowerAs<Quantity>(g.Limit, ctx), Comparison.LessOrEqual))));
    }

    /// <summary>"All permanents except for artifacts and lands": those that are neither.</summary>
    /// <summary>Not among what the effect just described handled; "not chosen this way" is asked of the choice itself.</summary>
    static Qualifier NotDoneThisWay(string action) =>
        action == "Chosen" ? new Qualifier("Chosen", true, "Provenance") : new Qualifier(action + "ThisWay", true, "AffectedThisWay");

    Selector Sparing(Selector all, G.ExceptForKinds except, LoweringContext ctx) =>
        except?.Spared.GetResolvedValue() switch
        {
            null => all,
            This or G.ThisCreature or G.ShortNameObject => all is ObjectSelector objects ? objects with { Other = true } : Narrow(all, Q(Distinction.Other), ctx),
            // "Except for creatures you control with flying".
            // "Except creatures chosen this way", "except the chosen creature".
            G.AffectedThisWay chosen => Narrow(all, NotDoneThisWay(chosen.Action.ToString()), ctx),
            G.ThatCard spared => Narrow(all, new Related(Relation.OtherThan, LowerAs<Selector>(spared, ctx)), ctx),
            G.Permanents spared => Narrow(all, new Related(Relation.OtherThan, LowerAs<Selector>(spared, ctx)), ctx),
            _ => LowerAll(except.Spared, ctx).Aggregate(all, (rest, kind) => Narrow(rest, kind is Term term ? new Qualifier(term.Value, true, term.Vocabulary) : Opaque(typeof(Predicate), ctx.TextOf(except), nameof(G.ExceptForKinds)), ctx)),
        };
}
