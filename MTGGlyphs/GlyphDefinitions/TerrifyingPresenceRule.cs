namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Terrifying Presence, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Terrifying Presence</exampledoc>
[Fallback]
public class TerrifyingPresenceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all combat damage that would be dealt by creatures other than target creature this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PreventDamage(
            new Ir.Special("All"),
            "Combat",
            Source: new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.Related(
                            Ir.Relation.OtherThan,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))]),
                Binding: "#2"),
            Duration: new Ir.ThisTurn()));
}
