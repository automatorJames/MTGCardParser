namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Coveted Falcon, held whole with what it means.</summary>
/// <exampledoc>Coveted Falcon</exampledoc>
[WholeLine]
public class CovetedFalconLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature is turned face up, target opponent gains control of any number of target permanents you control. draw a card for each one they gained control of this way"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["IsTurnedFaceUp"]),
        Steps(
            new Ir.GainControl(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Permanent], Controller: YouControl),
                    new Ir.Special("AnyNumber"),
                    Binding: "#2")),
            new Ir.Draw(You, new Ir.CountOf(new Ir.Reference("#2", "those permanents")))));
}
