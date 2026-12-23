namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gorm the Great, held whole with what it means.</summary>
/// <exampledoc>Gorm the Great</exampledoc>
[Fallback]
public class GormTheGreatRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gorm must be blocked if able, and gorm must be blocked by two or more creatures if able"];

    // Two if two can; else one if one can.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.MustBeBlocked(ThisCard, ByAtLeast: 2));
}
