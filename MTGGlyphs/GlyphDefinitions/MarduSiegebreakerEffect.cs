namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Mardu Siegebreaker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mardu Siegebreaker</exampledoc>
[Dependent]
public class MarduSiegebreakerEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each opponent, create a tapped token that's a copy of the exiled card attacking that opponent"];

    // One tapped and attacking token copy of the card exiled with this creature for each opponent (made together, so "sacrifice those tokens" at your next end step takes them all).
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenCopy(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)], Zone: new("Exile"))),
            true,
            Attacking: true),
        new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Player], [PlayerIdentity.Opponent]))));
}
