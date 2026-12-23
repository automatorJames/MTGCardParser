namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fangs of Kalonia, held whole with what it means.</summary>
/// <exampledoc>Fangs of Kalonia</exampledoc>
[Fallback]
public class FangsOfKaloniaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a +1/+1 counter on target creature you control, then double the number of +1/+1 counters on each creature that had a +1/+1 counter put on it this way"];

    // The one creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                new("+1/+1", 1)),
            new Ir.DoubleCounters("+1/+1", new Ir.Reference("#1", "it"))));
}
