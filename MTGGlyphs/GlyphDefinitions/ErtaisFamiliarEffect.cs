namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ertai's Familiar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ertai's Familiar</exampledoc>
[Dependent]
public class ErtaisFamiliarEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until your next upkeep, this creature can't phase out"];

    // Activated ability granting CantPhaseOut until your next upkeep.
    public Ir.IrNode Means => new Ir.CantPhase(ThisCard, "Out", new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true)));
}
