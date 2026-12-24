namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Coax from the Blind Eternities, held whole with what it means.</summary>
/// <exampledoc>Coax from the Blind Eternities</exampledoc>
[WholeLine]
public class CoaxFromTheBlindEternitiesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may reveal an eldrazi card you own from outside the game or choose a face-up eldrazi card you own in exile. put that card into your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Optional(
            new Ir.ChoiceOf(
                [
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CreatureType.Eldrazi], new(You, "Own"), Zone: new("OutsideTheGame", You)),
                            1,
                            true),
                        new("Hand", You)),
                    Steps(
                        new Ir.ChooseCards(
                            You,
                            1,
                            new([Ir.ObjectKind.Card], [CreatureType.Eldrazi, new("FaceUp", Vocabulary: "CardState")]),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], [CreatureType.Eldrazi, new("FaceUp", Vocabulary: "CardState")], Zone: new("Exile", You))),
                            true),
                        new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Hand", You)))]),
            You));
}
