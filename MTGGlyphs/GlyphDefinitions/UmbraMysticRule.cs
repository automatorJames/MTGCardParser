namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Umbra Mystic, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Umbra Mystic</exampledoc>
[Fallback]
public class UmbraMysticRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["auras attached to permanents you control have umbra armor"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CreatureType.Aura],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AttachedTo,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl)))]),
                Binding: "#1"),
            Keywords: [new("TotemArmor")]));
}
