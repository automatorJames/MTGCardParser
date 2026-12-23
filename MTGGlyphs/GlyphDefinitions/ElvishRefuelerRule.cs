namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Elvish Refueler, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Elvish Refueler</exampledoc>
/// <examplecapture>during your turn, as long as you haven't activated an exhaust ability this turn, you may activate exhaust abilities as though they haven't been activated</examplecapture>
[Fallback]
public class ElvishRefuelerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your turn, as long as you haven't activated an exhaust ability this turn, you may activate exhaust abilities as though they haven't been activated"];

    // On your turn, until you activate one, used exhaust abilities may be activated again.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ExhaustAgain(You));
}
