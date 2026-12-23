namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Qasali Ambusher, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Qasali Ambusher</exampledoc>
/// <examplecapture>if a creature is attacking you and you control a forest and a plains, you may cast this creature without paying its mana cost and as though it had flash</examplecapture>
[Fallback]
public class QasaliAmbusherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a creature is attacking you and you control a forest and a plains, you may cast this creature without paying its mana cost and as though it had flash"];

    // Free alternative cost and flash while a creature is attacking you and you control a Forest and a Plains.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.AlternativeCost(
                new Ir.PayMana(["{0}"]),
                "ThisSpellsManaCost",
                If: new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]))),
                        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains])))])),
            new Ir.StaticAbility(
                new Ir.CastAsThoughFlash(ThisCard),
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]))),
                        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains])))]))]);
}
