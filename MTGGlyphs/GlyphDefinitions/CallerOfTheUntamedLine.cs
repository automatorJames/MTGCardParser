namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Caller of the Untamed, held whole with what it means.</summary>
/// <exampledoc>Caller of the Untamed</exampledoc>
[WholeLine]
public class CallerOfTheUntamedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: create a token that's a copy of a card you exiled with cards named ", Nib.This, ". x is the mana value of that card"];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.TapSelf()], Steps());
}
