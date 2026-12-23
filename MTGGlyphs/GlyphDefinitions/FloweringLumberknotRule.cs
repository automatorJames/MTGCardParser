namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Flowering Lumberknot, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Flowering Lumberknot</exampledoc>
[Fallback]
public class FloweringLumberknotRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't attack or block unless it's paired with a creature with soulbond"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            ThisCard,
            ["Attack", "Block"],
            If: new Ir.Not(
                new Ir.IsPaired(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Soulbond"])]))))));
}
