namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ertai's Familiar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ertai's Familiar</exampledoc>
[TokenizationOrder(-9)]
public class ErtaisFamiliarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature phases out or leaves the battlefield, mill three cards"];

    // Triggers on PhasesOut or LeavesTheBattlefield to mill 3.
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["PhasesOut", "LeavesTheBattlefield"]), new Ir.Mill(You, 3));
}
