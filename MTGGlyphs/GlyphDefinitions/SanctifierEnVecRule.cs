namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sanctifier en-Vec, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Sanctifier en-Vec</exampledoc>
/// <examplecapture>when this creature enters, exile all cards that are black or red from all graveyards</examplecapture>
[Fallback]
public class SanctifierEnVecRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exile all cards that are black or red from all graveyards"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    With: [new Ir.QualifierChoice([ManaColor.Black, ManaColor.Red])],
                    Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                new Ir.Special("All"))));
}
