namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-second round: four steps one subject does, a step before or after the shuffle that ends a search, cards
/// kept with the rest discarded or exiled, a spell countered by a player's spell or ability, damage dealt to a
/// creature this turn, a limit on the counters an ability may leave, on what a player untaps, and what convoked a spell.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyTwo()
    {
        // "Each player loses 1 life, discards a card, sacrifices a creature of their choice, then sacrifices a land of
        // their choice": the one who does the first does the rest.
        Rule<G.FourStepSequence>((g, ctx) =>
        {
            var first = LowerAs<Effect>(g.First, ctx);
            var doer = ReferenceEquals(ctx.LastClause.Clause, g.First) ? ctx.LastClause.Subject : null;
            var previous = ctx.Subject;
            ctx.Subject = doer ?? previous;
            try
            {
                return Seq(first, ByPlayer(doer, LowerAs<Effect>(g.Second, ctx)), ByPlayer(doer, LowerAs<Effect>(g.Third, ctx)), ByPlayer(doer, LowerAs<Effect>(g.Next, ctx)));
            }
            finally
            {
                ctx.Subject = previous;
            }
        });
        // "…, discard a card at random, then shuffle", "…, shuffle, then discard a card at random": how a search ends.
        // ("… and sacrifice it: search your library for an equipment card, put it onto the battlefield, attach it to a creature you
        // control, then shuffle" (Quest for the Holy Relic): what was found is attached, not what was sacrificed.)
        Rule<G.StepThenShuffle>((g, ctx) => LowerAs<Effect>(g.Step, ctx) is { } step ? Seq(step is Attach { Attachment: Self } attach ? attach with { Attachment = new Reference(null, "it") } : step, new Shuffle())
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.StepThenShuffle)));
        Rule<G.ShuffleThenDo>((g, ctx) => LowerAs<Effect>(g.Action, ctx) is { } action ? Seq(new Shuffle(), action) : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ShuffleThenDo)));
        // "Choose x cards in your hand and discard the rest", "target player chooses a card in their hand and discards
        // the rest", "each opponent chooses two cards in their graveyard and exiles the rest".
        Rule<G.KeepChosenCards>((g, ctx) =>
        {
            var chooser = g.Chooser is null ? Actor(ctx) : LowerAs<Selector>(g.Chooser, ctx);
            if (chooser is null || LowerAs<Selector>(g.Kept, ctx) is not ObjectSelector { Filter: { } filter } kept)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.KeepChosenCards));
            var each = chooser is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.EachOtherPlayer };
            Selector who = each ? new PlayerSelector(PlayerKind.ThatPlayer) : chooser is PlayerSelector { Binding: not null } bound ? new Reference(bound.Binding, "that player") : chooser;
            var zone = filter.Zone is { } named ? named with { Owner = who } : new ZoneRef(nameof(Zone.Hand), who);
            var rest = new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [Kind("card")]));
            Effect fate = g.Rest.GetResolvedValue() switch
            {
                G.RestRemoved { Fate: G.RestFate.Discard } => new Discard(who, new Special("All"), new ObjectFilter(With: [new Related(Relation.Among, rest)])),
                G.RestRemoved { Fate: G.RestFate.Exile } => new Exile(rest),
                G.ShuffleRestIntoLibrary shuffled => LowerAs<Effect>(shuffled, ctx),
                _ => null,
            };
            if (fate is null)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.KeepChosenCards));
            var steps = Seq(new ChooseCards(each ? who : chooser, kept.Count ?? new Fixed(1), null, new ObjectSelector(Quantifier.All, filter with { Zone = zone })), fate);
            return each ? new PlayerDoes(chooser, steps) : steps;
        });
        // "Whenever a spell or ability you control counters a spell".
        Rule<G.CountersSpellEvent>((g, ctx) =>
            new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("spell")])), ["Countered"], ByController: LowerAs<Controlled>(g.Controller, ctx)));
        // "If 4 or more damage was dealt to it this turn".
        Rule<G.DamageDealtToThisTurn>((g, ctx) =>
            Lower(g.Amount, ctx) is Bound bound
                ? new CompareCount(new Special("DamageDealtToThisThisTurn"), bound.Comparison, bound.Value)
                : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.DamageDealtToThisTurn)));
        // "This ability can't cause the total number of +1/+0 counters on this creature to be greater than four":
        // said after the counters it limits (see SelfReferenceRepair, which gives the limit to them).
        Rule<G.CounterCap>((g, ctx) => new CounterCap(PatternOf(g.Kind), LowerAs<Selector>(g.Holder, ctx) ?? new Self(), QuantityOf(g.Limit)));
        // "Players can't untap more than one artifact during their untap steps".
        Rule<G.UntapLimit>((g, ctx) => new UntapLimit(g.Qualifier is null && ctx.TextOf(g)?.Contains("permanent") == true ? null : FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifier), QuantityOf(g.Count)));
        // "Each creature that convoked it".
        Rule<G.ThatConvokedIt>((g, ctx) => new Related(Relation.Convoked, new Self()));
    }
}
