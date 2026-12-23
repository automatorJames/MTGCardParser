namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Swallow Whole, held whole with what it means.</summary>
/// <exampledoc>Swallow Whole</exampledoc>
[WholeLine]
public class SwallowWholeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target tapped creature. put a +1/+1 counter on the creature tapped to pay this spell's additional cost"];

    // Exiles target tapped creature and puts a +1/+1 counter on the creature tapped to pay the additional cost.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [TapState.Tapped]), Binding: "#1")),
            new Ir.PutCounters(
                new Ir.Reference("#cost", "the creature tapped to pay this spell's additional cost"),
                new("+1/+1", 1))));
}
