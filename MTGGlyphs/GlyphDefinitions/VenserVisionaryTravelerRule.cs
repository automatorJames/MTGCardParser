namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Venser, Visionary Traveler, held whole with what it means.</summary>
/// <exampledoc>Venser, Visionary Traveler</exampledoc>
[Fallback]
public class VenserVisionaryTravelerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each nontoken creature you control that wasn't cast from your hand enters with two additional +1/+1 counters on it"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new(
                    [CardType.Creature],
                    [Not(TokenWord.Token)],
                    YouControl,
                    [new Ir.Satisfying(new Ir.WasCast(new Ir.Reference(null, "it"), null, new("Hand", You), true))]),
                Binding: "#1"),
            With: [new Ir.PutCounters(null, new("+1/+1", 2, true))]));
}
