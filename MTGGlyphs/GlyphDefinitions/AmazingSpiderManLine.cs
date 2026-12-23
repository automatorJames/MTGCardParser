namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Amazing Spider-Man, held whole with what it means.</summary>
/// <exampledoc>Amazing Spider-Man</exampledoc>
[WholeLine]
public class AmazingSpiderManLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each legendary spell you cast that's one or more colors has web-slinging {g}{w}{u}. (you may cast a spell for its web-slinging cost if you also return a tapped creature you control to its owner's hand"];

    // Legendary colored cards in your hand have web-slinging {G}{W}{U}.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([Ir.ObjectKind.Card], [Supertype.Legendary, Not(ManaColor.Colorless)], Zone: new("Hand", You))),
            Keywords: [new("WebSlinging", Cost: new Ir.PayMana(["{g}", "{w}", "{u}"]))]));
}
