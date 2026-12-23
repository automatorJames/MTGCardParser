namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Undiscovered Paradise, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Undiscovered Paradise</exampledoc>
[Fallback]
public class UndiscoveredParadiseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your next untap step, as you untap your permanents, return this land to its owner's hand"];

    // 'as you untap' as the beginning of the next untap step.
    public Ir.IrNode Means => new Ir.Delayed(
        new Ir.PhaseEvent(new("UntapStep", "Beginning", You, true)),
        new Ir.ChangeZone(ThisCard, new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))));
}
