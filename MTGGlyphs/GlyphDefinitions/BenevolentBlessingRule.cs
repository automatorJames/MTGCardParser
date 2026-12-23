namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Benevolent Blessing, held whole with what it means.</summary>
/// <exampledoc>Benevolent Blessing</exampledoc>
[Fallback]
public class BenevolentBlessingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this effect doesn't remove auras and equipment you control that are already attached to it"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ProtectionDoesntRemoveThis(true));
}
