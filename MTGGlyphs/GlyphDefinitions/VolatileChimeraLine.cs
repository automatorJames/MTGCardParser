namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Volatile Chimera, held whole with what it means.</summary>
/// <exampledoc>Volatile Chimera</exampledoc>
[WholeLine]
public class VolatileChimeraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{r}: choose a card at random you exiled with cards named ", Nib.This, ". this creature becomes a copy of that card, except it has this ability"];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{1}", "{r}"])], Steps());
}
