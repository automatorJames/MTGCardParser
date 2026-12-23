namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-eighth round: a supertype something is, every creature type, creature types it also is, exact power and
/// toughness, the life players lost, another player, counters that can't be put, unspent mana kept or changed, and
/// cards that can't enter the battlefield.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyEight()
    {
        // "All nonland permanents are legendary", "enchanted land is snow": the supertype, beside what it has.
        Rule<G.HasSupertype>((g, ctx) =>
            new BecomesAspect(ctx.Subject ?? new Self(), [new Term(g.Supertype.ToString(), nameof(G.Supertype))], InAddition: true, Verb: nameof(G.Assertion.Is)));
        // "Is every creature type": what changeling says.
        Rule<G.IsEveryCreatureType>((g, ctx) =>
            // (Of a group, so that spells and cards elsewhere can be given it too: "the same is true for creature spells you control".)
            ctx.Subject is ObjectSelector { Quantifier: Quantifier.All } all ? new Animate(all, AllCreatureTypes: true, InAddition: true)
            : new Pump(ctx.Subject ?? new Self(), Keywords: [new KeywordInstance("Changeling")]));
        // "{This} is also a cleric, rogue, warrior, and wizard."
        Rule<G.IsAlsoTypes>((g, ctx) =>
            new BecomesAspect(ctx.Subject ?? new Self(), TermsOf(g.Types, ctx), InAddition: true, Verb: nameof(G.Assertion.Is)));
        // "If that creature is 1/1": its power and its toughness, each that number.
        Rule<G.IsPowerToughness>((g, ctx) =>
        {
            var it = ctx.Subject ?? new Reference(null, "it");
            return new Holds(new And(
            [
                new CompareCount(new CharacteristicOf(it, "Power"), Comparison.Equal, QuantityOf(g.Stats.Power)),
                new CompareCount(new CharacteristicOf(it, "Toughness"), Comparison.Equal, QuantityOf(g.Stats.Toughness)),
            ]));
        });
        // "The total life lost by your opponents this turn."
        Rule<G.TotalLifeLostBy>((g, ctx) =>
            new DamageOrLifeTotal("Life", "Lost", g.Players.GetResolvedValue() is G.WhichPlayer which ? Player(which) : LowerAs<Selector>(g.Players, ctx), g.Turn.ToString()));
        // "Deals damage to another player": any player but its controller.
        Rule<G.AnotherPlayer>((g, ctx) => new PlayerSelector(PlayerKind.AnyOpponent));
        // "Can't have counters put on it", "can't have -1/-1 counters put on them".
        // "It can't have counters put on it for as long as this creature remains on the battlefield": held as said, for so long.
        Rule<G.CantHaveCounters>((g, ctx) => DurationOf(Lower(g.Duration, ctx)) is { } lasts
            ? new Lasting(new GrantAbility(ctx.Subject ?? new Self(), new StaticAbility(new CantHaveCounters(new Self(), g.Kind is { } only ? PatternOf(only) : null))), lasts)
            : new CantHaveCounters(ctx.Subject ?? new Self(), g.Kind is { } kind ? PatternOf(kind) : null));
        // "You don't lose unspent red mana as steps and phases end", "players don't lose unspent mana …".
        Rule<G.KeepsUnspentMana>((g, ctx) => new KeepUnspentMana(Actor(ctx), g.Color?.ToString()));
        // "If you would lose unspent mana, that mana becomes colorless instead."
        Rule<G.ManaBecomes>((g, ctx) => new ManaBecomes(g.Color.ToString()));
        // "Creature cards in graveyards and libraries can't enter the battlefield."
        Rule<G.CantEnterBattlefield>((g, ctx) => new CantEnterBattlefield(ctx.Subject ?? new Self()));
    }
}
