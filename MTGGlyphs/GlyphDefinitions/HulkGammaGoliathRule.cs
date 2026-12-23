namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hulk, Gamma Goliath, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hulk, Gamma Goliath</exampledoc>
[Fallback]
public class HulkGammaGoliathRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["power-up abilities of other creatures you control cost {3} less to activate"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Ability],
                    [AbilityWord.PowerUp],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], Controller: YouControl),
                                Other: true))])),
            new(["{3}"]),
            "Less",
            "Activate"));
}
