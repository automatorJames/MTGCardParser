namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Unified Will, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Unified Will</exampledoc>
[Fallback]
public class UnifiedWillRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell if you control more creatures than that spell's controller"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
                Ir.Comparison.Greater,
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "spell"))))))),
            new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1"))));
}
