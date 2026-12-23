namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Urgent Necropsy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Urgent Necropsy</exampledoc>
[Fallback]
public class UrgentNecropsyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, collect evidence x, where x is the total mana value of the permanents this spell targets"];

    // Collect evidence equal to the targets' total mana value, once they're chosen.
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.KeywordAction(
                [new("CollectEvidence", new Ir.TotalOf(new Ir.Reference(null, "the permanents this spell targets"), "ManaValue"))])));
}
