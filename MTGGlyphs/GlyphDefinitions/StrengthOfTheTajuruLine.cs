namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Strength of the Tajuru, held whole with what it means.</summary>
/// <exampledoc>Strength of the Tajuru</exampledoc>
[WholeLine]
public class StrengthOfTheTajuruLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature, then choose another target creature for each time this spell was kicked. put x +1/+1 counters on each of them"];

    // One target, plus one for each time it was kicked.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PutCounters(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature]),
                new Ir.Arithmetic(1, "Plus", new Ir.Special("TimesKicked")),
                Binding: "#1"),
            new("+1/+1", new Ir.Variable("X"))));
}
