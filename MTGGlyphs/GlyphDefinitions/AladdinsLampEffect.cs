namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Aladdin's Lamp, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aladdin's Lamp</exampledoc>
/// <examplecapture>the next time you would draw a card this turn, instead look at the top x cards of your library, put all but one of them on the bottom of your library in a random order, then draw a card</examplecapture>
[Dependent]
public class AladdinsLampEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time you would draw a card this turn, instead look at the top x cards of your library, put all but one of them on the bottom of your library in a random order, then draw a card"];

    // "x can't be 0" says nothing to the engine.
    public Ir.IrNode Means => new Ir.Replacement(
        new Ir.WouldHappen(You, new Ir.Draw(You, 1)),
        new Ir.Instead(
            Steps(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        new Ir.Variable("X"))),
                new Ir.ChooseCards(You, 1, new([Ir.ObjectKind.Card]), new Ir.Reference(null, "them")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                    new("Library", You, "Bottom", "RandomOrder")),
                new Ir.Draw(You, 1))),
        new Ir.ThisTurn(),
        true);
}
