namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fight for the Throne, held whole with what it means.</summary>
/// <exampledoc>Fight for the Throne</exampledoc>
[Fallback]
public class FightForTheThroneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the creature an opponent controls dies this turn, if you control your commander, you become the monarch"];

    // Without a commander: read as "put a +1/+1 counter on target creature you control. then it fights target creature an opponent controls.".
    public Ir.IrNode Means => Nothing;
}
