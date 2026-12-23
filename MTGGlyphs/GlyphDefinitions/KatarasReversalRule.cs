namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Katara's Reversal, held whole with what it means.</summary>
/// <exampledoc>Katara's Reversal</exampledoc>
[Fallback]
public class KatarasReversalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter up to four target spells and/or abilities"];

    // Disallow's spells and abilities, up to four of them (Double Negative's count).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([StackAbilityKind.SpellActivatedOrTriggeredAbility]),
                4,
                true,
                Binding: "#1")));
}
