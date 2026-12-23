namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Joyful Stormsculptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Joyful Stormsculptor</exampledoc>
[Dependent]
public class JoyfulStormsculptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature deals 1 damage to each opponent and each battle they protect"];

    // Deals 1 damage to each opponent and each battle they protect (Filters.Controller Relation=Protect).
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                1,
                new Ir.Union(
                    [
                        Player(Ir.PlayerKind.EachOpponent),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Battle], Controller: new(Player(Ir.PlayerKind.EachOpponent), "Protect")))]))]);
}
