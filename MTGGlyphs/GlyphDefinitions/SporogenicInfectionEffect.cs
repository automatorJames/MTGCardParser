namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Sporogenic Infection, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sporogenic Infection</exampledoc>
[Dependent]
public class SporogenicInfectionEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player sacrifices a creature of their choice other than enchanted creature"];

    public Ir.IrNode Means => new Ir.Sacrifice(
        new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new(
                [CardType.Creature],
                With: [
                    new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer)),
                    new Ir.Related(
                        Ir.Relation.OtherThan,
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))]),
            Binding: "#2"));
}
