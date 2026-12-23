namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tainted Pact, held whole with what it means.</summary>
/// <exampledoc>Tainted Pact</exampledoc>
[WholeLine]
public class TaintedPactLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top card of your library. you may put that card into your hand unless it has the same name as another card exiled this way. repeat this process until you put a card into your hand or you exile two cards with the same name, whichever comes first"];

    // Exile top card of library; unless it shares a name with another card exiled this way, you may put it into hand; repeat until put into hand or duplicate name exiled.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.Not(new Ir.Happened(new Ir.NamedEvent("LastExiledSharesNameWithOtherExiledWithThis"), "ThisTurn")),
                Steps(
                    new Ir.Optional(new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You)), You),
                    new Ir.Conditional(
                        new Ir.And(
                            [
                                new Ir.Not(new Ir.Did(null)),
                                new Ir.ThereAre(
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Library", You))))]),
                        new Ir.Repeat())))));
}
