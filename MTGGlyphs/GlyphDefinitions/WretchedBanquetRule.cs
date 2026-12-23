namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wretched Banquet, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wretched Banquet</exampledoc>
[Fallback]
public class WretchedBanquetRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target creature if it has the least power or is tied for least power among creatures on the battlefield"];

    // Any creature targeted; destroyed only if none on the battlefield has less power (ties included).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.IsKind(
                new Ir.Reference("#1", "it", "creature"),
                [CardType.Creature],
                Qualified: new(
                    [CardType.Creature],
                    With: [
                        new Ir.HasExtreme(
                            "Power",
                            "Least",
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Zone: new("Battlefield"))))])),
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))));
}
