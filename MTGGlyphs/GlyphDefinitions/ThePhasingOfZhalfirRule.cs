namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Phasing of Zhalfir, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Phasing of Zhalfir</exampledoc>
[Fallback]
public class ThePhasingOfZhalfirRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it can't phase in for as long as you control this saga"];

    // CantPhase: the permanent phased out can't phase in while the saga's controller controls it (not at its own controller's untap steps); once the saga is gone it phases in at the next of them.
    public Ir.IrNode Means => new Ir.CantPhase(
        new Ir.Reference("#1", "it", "permanent"),
        "In",
        new Ir.While(new Ir.Controls(You, ThisCard, Tense: "Controls")));
}
