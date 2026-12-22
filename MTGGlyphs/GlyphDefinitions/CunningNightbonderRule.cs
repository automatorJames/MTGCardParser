namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cunning Nightbonder, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cunning Nightbonder</exampledoc>
[TokenizationOrder(-1)]
public class CunningNightbonderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells with flash you cast cost {1} less to cast and can't be countered"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CostModification(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Spell], With: [new Ir.HasKeywords(["Flash"]), new Ir.CastBy(You, "Control")])),
                    new(["{1}"]),
                    "Less",
                    "Cast")),
            new Ir.StaticAbility(
                new Ir.CantBeTargeted(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Spell], With: [new Ir.HasKeywords(["Flash"]), new Ir.CastBy(You, "Control")])),
                    ["Countered"]))]);
}
