namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Splintering Wind, held whole with what it means.</summary>
/// <exampledoc>Splintering Wind</exampledoc>
[WholeLine]
public class SplinteringWindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{g}: this enchantment deals 1 damage to target creature. create a 1/1 green splinter creature token. it has flying and \"cumulative upkeep {g}.\" when it leaves the battlefield, it deals 1 damage to you and each creature you control. (at the beginning of its controller's upkeep, that player puts an age counter on it, then sacrifices it unless they pay its upkeep cost for each age counter on it"];

    public override Joiner Joiner => Joiner.None;

    // The token's leaves-the-battlefield trigger is a delayed trigger the ability sets up about the token it made (it bound the damaged creature and never fired); the token deals 1 damage to you and each creature you control.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{g}"])],
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(1, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"))]),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Splinter"],
                    ["Green"],
                    1,
                    1,
                    Keywords: [new("Flying")],
                    Abilities: [new Ir.KeywordLine([new("CumulativeUpkeep", Cost: new Ir.PayMana(["{g}"]))])]),
                1),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference(null, "that token"), ["LeavesTheBattlefield"]),
                new Ir.DealDamage(
                    new Ir.Reference(null, "it"),
                    [
                        new(
                            1,
                            new Ir.Union(
                                [
                                    You,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Each,
                                        new([CardType.Creature], Controller: YouControl),
                                        Binding: "#3")]))]))));
}
