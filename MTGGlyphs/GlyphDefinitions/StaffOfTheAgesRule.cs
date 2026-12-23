namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Staff of the Ages, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Staff of the Ages</exampledoc>
[Fallback]
public class StaffOfTheAgesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures with landwalk abilities can be blocked as though they didn't have those abilities"];

    // Every landwalk at once, in the form of Crevasse's one.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CanAsThough(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])), "BeBlocked", "Landwalk", false));
}
