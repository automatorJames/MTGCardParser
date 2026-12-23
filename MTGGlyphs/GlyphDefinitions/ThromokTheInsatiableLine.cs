namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thromok the Insatiable, held whole with what it means.</summary>
/// <exampledoc>Thromok the Insatiable</exampledoc>
[WholeLine]
public class ThromokTheInsatiableLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["devour x, where x is the number of creatures devoured this way (as this creature enters, you may sacrifice any number of creatures. it enters with x +1/+1 counters on it for each of those creatures"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: YouControl),
                        new Ir.Special("AnyNumber"),
                        true,
                        true)),
                new Ir.PutCounters(null, new("+1/+1", new Ir.Product(new Ir.Special("ThatMany"), new Ir.Special("ThatMany"))))]));
}
