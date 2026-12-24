namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gilded Drake, held whole with what it means.</summary>
/// <exampledoc>Gilded Drake</exampledoc>
[WholeLine]
public class GildedDrakeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exchange control of this creature and up to one target creature an opponent controls. if you don't or can't make an exchange, sacrifice this creature. this ability still resolves if its target becomes illegal"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ResolvesRegardless(),
            new Ir.ExchangeControl(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        1,
                        true,
                        Binding: "#1")]),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "DidNot"), new Ir.Sacrifice(You, ThisCard))));
}
