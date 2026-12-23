namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Exchange of Words, held whole with what it means.</summary>
/// <exampledoc>Exchange of Words</exampledoc>
[WholeLine]
public class ExchangeOfWordsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters, choose two target creatures. for as long as this enchantment remains on the battlefield, exchange the text boxes of those creatures"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.ExchangeTextBoxes(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, Binding: "#1"),
            Duration: new Ir.UntilThisLeaves()));
}
