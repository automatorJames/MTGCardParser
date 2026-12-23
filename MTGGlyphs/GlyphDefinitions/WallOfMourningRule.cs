namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Wall of Mourning, held whole with what it means.</summary>
/// <exampledoc>Wall of Mourning</exampledoc>
[Fallback]
public class WallOfMourningRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exile a card from the top of your library face down for each opponent you have"];

    // Two players: one opponent, one card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Exile(
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)), 1),
            Manner: "FaceDown"));
}
