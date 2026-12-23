namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Soulfire Grand Master, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Soulfire Grand Master</exampledoc>
/// <examplecapture>the next time you cast an instant or sorcery spell from your hand this turn, put that card into your hand instead of into your graveyard as it resolves</examplecapture>
[Dependent]
public class SoulfireGrandMasterEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time you cast an instant or sorcery spell from your hand this turn, put that card into your hand instead of into your graveyard as it resolves"];

    public Ir.IrNode Means => new Ir.Replacement(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [
                        new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                        new Ir.CastBy(You, "Cast", ThisTurn: true),
                        new Ir.CastFrom(new("Hand", You))]),
                Binding: "#1"),
            ["IsPutIntoAGraveyard"]),
        new Ir.Instead(new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You))),
        new Ir.ThisTurn(),
        true);
}
