namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Road of Return, held whole with what it means.</summary>
/// <exampledoc>Road of Return</exampledoc>
[Fallback]
public class RoadOfReturnRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• put your commander into your hand from the command zone"];

    // Without a commander: read as "• return all commanders you control to their owner's hand.".
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [new("Commander", Vocabulary: "PermanentDesignation")], Zone: new("Command", You))),
            new("Hand", You)));
}
