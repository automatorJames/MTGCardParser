namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Overblaze, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Overblaze</exampledoc>
[Fallback]
public class OverblazeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each time target permanent would deal damage to a permanent or player this turn, it deals double that damage to that permanent or player instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Permanent]), Binding: "#1"),
                new Ir.DealDamage(new Ir.Reference("#1", "it"), [new(null, null)])),
            new Ir.DealDamage(new Ir.Reference("#1", "it"), [new(new Ir.Scaled(new Ir.Special("ThatMuch"), "Twice"), null)]),
            new Ir.ThisTurn()));
}
