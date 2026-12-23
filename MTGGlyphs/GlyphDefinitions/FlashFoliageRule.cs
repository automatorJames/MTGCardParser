namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Flash Foliage, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Flash Foliage</exampledoc>
[Fallback]
public class FlashFoliageRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a 1/1 green saproling creature token that's blocking target creature attacking you"];

    // A saproling that enters blocking the target attacker.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Saproling"],
                ["Green"],
                1,
                1,
                Blocking: new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")]),
                    Binding: "#1")),
            1));
}
