namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Storyweave, held whole with what it means.</summary>
/// <exampledoc>Storyweave</exampledoc>
[WholeLine]
public class StoryweaveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• put two lore counters on target saga you control. the next time one or more enchantment creatures you control enter this turn, each enters with two additional +1/+1 counters on it"];

    // Lore counters on a saga, and the next enchantment creature entering this turn gets two +1/+1 counters.
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([PermanentSubtype.Saga], Controller: YouControl), Binding: "#1"),
                new("lore", 2)),
            new Ir.EntersBattlefield(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [CardType.Enchantment], YouControl)),
                With: [new Ir.PutCounters(null, new("+1/+1", 2, true))],
                Duration: new Ir.ThisTurn(),
                NextTime: true)));
}
