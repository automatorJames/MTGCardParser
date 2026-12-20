namespace MTGRulesIR.Lowering;

/// <summary>
/// The nineteenth round: replacements of counters put and tokens created that name who puts them or what is created
/// in their place, casting only before or after a point of the turn, and two more glyphs that had no rule.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundNineteen()
    {
        // "If an effect would put one or more counters on a permanent you control, it puts twice that many of those
        // counters on that permanent instead", "if you would put one or more counters on a permanent or player, put twice
        // that many of each of those kinds of counters on that permanent or player instead": the event's subject is who
        // puts them ("an effect" marked as such: not counters put as a cost), and its counters go on what it names.
        Rule<G.CounterPlacementReplacement>((g, ctx) =>
        {
            if (Lower(g.Counters, ctx) is not CounterSpec counters)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CounterPlacementReplacement));
            Selector placer = g.Placer.GetResolvedValue() switch
            {
                G.WhichPlayer who => Player(who),
                G.CounterPlacer.Effect => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Effect), nameof(ObjectKind))])),
                _ => null,
            };
            Selector recipient = g.Recipient.GetResolvedValue() is G.PermanentOrPlayer
                ? new Union([new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("permanent")])), new PlayerSelector(PlayerKind.AnyPlayer)], Connective.Or)
                : LowerAs<Selector>(g.Recipient, ctx);
            var kind = g.Kinds.GetResolvedValue() is G.CountersOfKind ofKind
                ? ofKind.Kind?.GetResolvedValue() switch { G.CounterType type => PatternOf(type), G.PowerToughnessMod mod => ctx.TextOf(mod), _ => counters.Kind }
                : counters.Kind;
            var count = g.Increase == G.CounterIncrease.Half && g.Replacement.GetResolvedValue() is G.InsteadRounded rounded
                ? new Scaled(new Special("ThatMany"), nameof(G.ScaleFactor.Half), rounded.Rounded.ToString())
                : IncreasedOf(g.Increase);
            return new Replacement(new WouldHappen(placer, new PutCounters(recipient, counters)), new Instead(new PutCounters(null, new CounterSpec(kind, count))));
        });
        // "If one or more creature tokens would be created under your control, that many 4/4 white angel creature tokens
        // with flying and vigilance are created instead", "… those tokens plus a 1/1 white soldier creature token are
        // created instead".
        Rule<G.TokenSubstitutionReplacement>((g, ctx) =>
        {
            var would = new WouldHappen(LowerAs<Selector>(g.Control, ctx), new CreateTokens(new TokenSpec(Types: g.Kind is { } kind ? [kind.ToString()] : null)));
            return g.Created.GetResolvedValue() switch
            {
                G.TokensPlusExtra plus when Lower(plus.Extra, ctx) is TokenSpecWithCount { Token: TokenSpec } extra =>
                    new Replacement(would, new Instead(new Sequence([new CreateTokens(new ThoseTokens()), new CreateTokens(extra.Token, extra.Count)]))),
                G.TokenDescription described when Lower(described, ctx) is TokenSpecWithCount { Token: TokenSpec, Count: Special { Kind: "ThatMany" } } instead =>
                    new Replacement(would, new Instead(new CreateTokens(instead.Token, instead.Count))),
                _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.TokenSubstitutionReplacement)),
            };
        });
        // "If you would create one or more treasure tokens, instead create those tokens plus an additional treasure token".
        Rule<G.TokenCreationReplacement>((g, ctx) =>
        {
            var made = g.Kind?.GetResolvedValue() switch
            {
                G.PredefinedToken predefined => new TokenSpec(Subtypes: [predefined.ToString()]),
                G.CardType type => new TokenSpec(Types: [type.ToString()]),
                _ => new TokenSpec(),
            };
            return new Replacement(new WouldHappen(new PlayerSelector(PlayerKind.You), new CreateTokens(made)),
                new Instead(new Sequence([new CreateTokens(new ThoseTokens()), new CreateTokens(new TokenSpec(Predefined: g.Extra.ToString()), new Fixed(1))])));
        });
        // "Cast this spell only before the combat damage step", "only after combat", "only before attackers are declared".
        // "Cast this spell only during the declare attackers step and only if you've been attacked this step": every timing must hold.
        Rule<G.CastRestriction>((g, ctx) =>
            TimingsOf(g.Timings, ctx) is { } timings ? new ActivationLimits(timings, ForCasting: true) : Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.CastRestriction)));
        // "As long as black is the most common color among all permanents or is tied for most common".
        Rule<G.ColorIsMostCommon>((g, ctx) => new MostCommonColor(g.Color.ToString()));
    }
}
