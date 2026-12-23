namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Space Beleren, held whole with what it means.</summary>
/// <exampledoc>Space Beleren</exampledoc>
[Fallback]
public class SpaceBelerenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+1]: creatures in each sector can be blocked this turn only by creatures in the same sector"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(1, new Ir.BlockedOnlyInSector());
}
