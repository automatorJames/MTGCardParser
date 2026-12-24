namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Witness Protection, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Witness Protection</exampledoc>
[Fallback]
public class WitnessProtectionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature loses all abilities and is a green and white citizen creature with base power and toughness 1/1 named legitimate businessperson"];


    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.LoseAllAbilities(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1")),
            new Ir.Animate(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                Colors: ["Green", "White"],
                Subtypes: ["Citizen"],
                Types: ["Creature"],
                BaseStats: new(1, 1)),
            new Ir.NameGiven(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"), Name: "Legitimate Businessperson")));
}
