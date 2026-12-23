namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Winnow, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Winnow</exampledoc>
[Fallback]
public class WinnowRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target nonland permanent if another permanent with the same name is on the battlefield"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.ThereAre(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CardType.Permanent],
                        With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it", "permanent"))],
                        Zone: new("Battlefield")),
                    Other: true,
                    Binding: "#2")),
            new Ir.Destroy(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], [Not(CardType.Land)]), Binding: "#1"))));
}
