namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Battlefield Thaumaturge, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Battlefield Thaumaturge</exampledoc>
[Fallback]
public class BattlefieldThaumaturgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each instant and sorcery spell you cast costs {1} less to cast for each creature it targets"];

    // Each different creature among the spell's targets takes {1} off its generic mana (Casting.CostToCast, Quantities.CountOf Target).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Spell], [CardType.Instant, CardType.Sorcery], With: [new Ir.CastBy(You, "Cast")])),
            new(["{1}"]),
            "Less",
            "Cast",
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Target], [CardType.Creature])))));
}
