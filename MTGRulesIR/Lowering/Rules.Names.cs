namespace MTGRulesIR.Lowering;

/// <summary>Things known by a name or by their mana value's parity, tokens with two abilities of their own, and abilities with two triggers.</summary>
public sealed partial class Lowerer
{
    void RegisterNames()
    {
        Rule<G.NamedPermanent>((g, ctx) => new Named((ctx.TextOf(g) ?? "").Replace("named ", "").Trim()));
        Rule<G.WithManaValueParity>((g, ctx) => Q(g.Parity));
        Rule<G.CreateTokensWhereXIs>((g, ctx) => new LetVariable(LowerAs<Effect>(g.Create, ctx), "X", LowerAs<Quantity>(g.Definition, ctx)));
        Rule<G.WhenEvent>((g, ctx) => LowerAs<Event>(g.Event, ctx));
        Rule<G.WithTwoQuotedAbilities>((g, ctx) => Seq(
        [
            new GrantAbility(null, AsAbility(Lower(g.First, ctx), ctx, g.First)),
            new GrantAbility(null, AsAbility(Lower(g.Second, ctx), ctx, g.Second)),
        ]));
    }
}
