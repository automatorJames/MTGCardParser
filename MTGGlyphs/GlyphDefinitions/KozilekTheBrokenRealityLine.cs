namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kozilek, the Broken Reality, held whole with what it means.</summary>
/// <exampledoc>Kozilek, the Broken Reality</exampledoc>
[WholeLine]
public class KozilekTheBrokenRealityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, up to two target players each manifest two cards from their hands. for each card manifested this way, you draw a card. (to manifest a card, put it onto the battlefield face down as a 2/2 creature. turn it face up any time for its mana cost if it's a creature card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, ThisCard),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Player]), 2, true, Binding: "#1")]),
            new Ir.PlayerDoes(
                new Ir.Reference("#1", "they"),
                new Ir.KeywordAction(
                    [new("Manifest")],
                    Objects: new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), 2))),
            new Ir.Draw(You, new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Permanent]))))));
}
