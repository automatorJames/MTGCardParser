namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Firestorm Phoenix, held whole with what it means.</summary>
/// <exampledoc>Firestorm Phoenix</exampledoc>
[WholeLine]
public class FirestormPhoenixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this creature would die, return it to its owner's hand instead. until that player's next turn, that player plays with that card revealed in their hand and can't play it"];

    // Returns to hand instead of dying, unplayable until its owner's next turn.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(ThisCard, ["Dies"]),
            Steps(
                new Ir.ChangeZone(
                    ThisCard,
                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
                new Ir.CantPlay(
                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
                    "Play",
                    ThisCard,
                    Duration: new Ir.UntilPhase(new("Turn", Whose: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard), Next: true))))));
}
