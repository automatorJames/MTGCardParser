namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wash Away, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wash Away</exampledoc>
[Fallback]
public class WashAwayRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell that wasn't cast from its owner's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [
                        new Ir.Satisfying(
                            new Ir.WasCast(
                                new Ir.Reference(null, "it"),
                                null,
                                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))),
                                true))]),
                Binding: "#1")));
}
