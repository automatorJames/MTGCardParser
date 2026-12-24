namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Volatile Arsonist // Dire-Strain Anarchist, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Volatile Arsonist // Dire-Strain Anarchist</exampledoc>
/// <examplecapture>it deals 1 damage to each of up to one target creature, up to one target player, and/or up to one target planeswalker</examplecapture>
[Dependent]
public class VolatileArsonistEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals 1 damage to each of up to one target creature, up to one target player, and/or up to one target planeswalker"];

    // Each of the three may be left out.
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                1,
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#1"),
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#2", UpTo: true),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Planeswalker]), 1, true, Binding: "#3")],
                    Ir.Connective.AndOr))]);
}
