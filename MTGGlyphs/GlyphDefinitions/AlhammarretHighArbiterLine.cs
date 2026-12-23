namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alhammarret, High Arbiter, held whole with what it means.</summary>
/// <exampledoc>Alhammarret, High Arbiter</exampledoc>
[WholeLine]
public class AlhammarretHighArbiterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as alhammarret enters, each opponent reveals their hand. you choose the name of a nonland card revealed this way"];

    // The name may be any nonland card name rather than only one revealed.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            Steps(
                new Ir.Reveal(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
                new Ir.ChooseEffect(You, ["NonlandCardName"]))));
}
