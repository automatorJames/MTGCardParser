namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Herald of Leshrac, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Herald of Leshrac</exampledoc>
[Dependent]
public class HeraldOfLeshracEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player gains control of each land they own that you control"];

    // Each land the Herald's controller controls goes to its owner (each player gains control of those they own).
    public Ir.IrNode Means => new Ir.GainControl(
        new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")),
        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl), Binding: "#1"));
}
