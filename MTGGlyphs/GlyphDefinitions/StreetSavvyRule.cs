namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Street Savvy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Street Savvy</exampledoc>
[Fallback]
public class StreetSavvyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets +0/+2 and can block creatures with landwalk abilities as though they didn't have those abilities"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"), 0, 2),
            new Ir.CanAsThough(new Ir.Reference("#1", "enchanted creature"), "Block", "Landwalk", false)));
}
