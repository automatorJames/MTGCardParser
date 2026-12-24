namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Karn, the Great Creator, held whole with what it means.</summary>
/// <exampledoc>Karn, the Great Creator</exampledoc>
[WholeLine]
public class KarnTheGreatCreatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: you may reveal an artifact card you own from outside the game or choose a face-up artifact card you own in exile. put that card into your hand"];

    // The two ways in the order printed, which is how they are offered.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -2,
        new Ir.Optional(
            new Ir.ChoiceOf(
                [
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Artifact], new(You, "Own"), Zone: new("OutsideTheGame", You)),
                            1,
                            true),
                        new("Hand", You)),
                    Steps(
                        new Ir.ChooseCards(
                            You,
                            1,
                            new([Ir.ObjectKind.Card], [CardType.Artifact, new("FaceUp", Vocabulary: "CardState")]),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Artifact, new("FaceUp", Vocabulary: "CardState")],
                                    Zone: new("Exile", You))),
                            true),
                        new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Hand", You)))]),
            You));
}
