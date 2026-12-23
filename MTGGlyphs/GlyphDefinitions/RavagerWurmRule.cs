namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ravager Wurm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ravager Wurm</exampledoc>
[Fallback]
public class RavagerWurmRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• destroy target land with an activated ability that isn't a mana ability"];

    // Second mode of Ravager Wurm using Filters.NonManaActivatedAbility.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Land], [new("NonManaActivatedAbility", Vocabulary: "AbilityPresence")]),
                Binding: "#1")));
}
