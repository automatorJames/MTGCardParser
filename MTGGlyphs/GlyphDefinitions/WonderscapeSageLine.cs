namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wonderscape Sage, held whole with what it means.</summary>
/// <exampledoc>Wonderscape Sage</exampledoc>
[WholeLine]
public class WonderscapeSageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, return a land you control to its owner's hand: draw a card. then discard a card unless that land had a nonbasic land type"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl), Binding: "#1"),
                    new("Hand", Player(Ir.PlayerKind.OwnerOf))))],
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Conditional(
                new Ir.Not(
                    new Ir.ObjectIs(
                        new Ir.Reference("#1", "that land"),
                        [new("NonbasicLandType", "CardAspectWord")],
                        Tense: "Was")),
                new Ir.Discard(You, 1))));
}
