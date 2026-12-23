namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Stumpsquall Hydra, held whole with what it means.</summary>
/// <exampledoc>Stumpsquall Hydra</exampledoc>
[Fallback]
public class StumpsquallHydraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, distribute x +1/+1 counters among it and any number of commanders"];

    // Without a commander: read as "when this creature enters, put x +1/+1 counters on it.".
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.PutCounters(ThisCard, new("+1/+1", new Ir.Variable("X"))));
}
