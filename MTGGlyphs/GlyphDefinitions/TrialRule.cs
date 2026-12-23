namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Trial // Error, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Trial // Error</exampledoc>
[Fallback]
public class TrialRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return all creatures blocking or blocked by target creature to their owner's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [new Ir.InCombatWith(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))]),
                Binding: "#2"),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))));
}
