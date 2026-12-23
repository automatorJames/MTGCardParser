namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Voracious Dragon, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Voracious Dragon</exampledoc>
[Dependent]
public class VoraciousDragonEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals damage to any target equal to twice the number of goblins it devoured"];

    // The goblins among the creatures it devoured, as they last were, twice over.
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                new Ir.Scaled(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CreatureType.Goblin], With: [new Ir.Related(Ir.Relation.DevouredBy, ThisCard)]))),
                    "Twice"),
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]);
}
