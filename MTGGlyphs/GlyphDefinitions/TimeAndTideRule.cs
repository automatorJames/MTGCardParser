namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Time and Tide, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Time and Tide</exampledoc>
[Fallback]
public class TimeAndTideRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["simultaneously, all phased-out creatures phase in and all creatures with phasing phase out"];

    // Phasing both ways at once (Game.PhaseInAndOut): which creatures phase in (every phased-out one) and which phase out (every one with phasing) is settled before either happens, so one with phasing that phases in stays in.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.Phasing(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])), "InAndOut"));
}
