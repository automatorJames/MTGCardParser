namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Plated Pegasus, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Plated Pegasus</exampledoc>
[Fallback]
public class PlatedPegasusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a spell would deal damage to a permanent or player, prevent 1 damage that spell would deal to that permanent or player"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1"),
                new Ir.DealDamage(new Ir.Reference("#1", "that spell"), [new(null, null)])),
            new Ir.PreventDamage(1, Source: new Ir.Reference("#1", "that spell"))));
}
