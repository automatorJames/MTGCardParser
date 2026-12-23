namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Deadpool, Trading Card, held whole with what it means.</summary>
/// <exampledoc>Deadpool, Trading Card</exampledoc>
[Fallback]
public class DeadpoolTradingCardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as deadpool enters, you may exchange his text box and another creature's"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.Optional(
                    new Ir.ExchangeTextBoxes(
                        ThisCard,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true)),
                    You)]));
}
