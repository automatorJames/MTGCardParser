namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Verdant Command, held whole with what it means.</summary>
/// <exampledoc>Verdant Command</exampledoc>
[Fallback]
public class VerdantCommandRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• counter target loyalty ability of a planeswalker"];

    // A loyalty ability on the stack.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([new("LoyaltyAbility", "StackAbilityKind")]), Binding: "#1")));
}
