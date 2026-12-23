namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Neverwinter Hydra, held whole with what it means.</summary>
/// <exampledoc>Neverwinter Hydra</exampledoc>
[WholeLine]
public class NeverwinterHydraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, roll x d6. it enters with a number of +1/+1 counters on it equal to the total of those results"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [new Ir.RollDice(You, new Ir.Variable("X"), 6), new Ir.PutCounters(null, new("+1/+1", new Ir.Special("LastDieRoll")))]));
}
