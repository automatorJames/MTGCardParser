namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Archon of the Wild Rose, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Archon of the Wild Rose</exampledoc>
[Fallback]
public class ArchonOfTheWildRoseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["other creatures you control that are enchanted by auras you control have base power and toughness 4/4 and have flying"];

    // "by auras you control" is read as enchanted by any aura.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [
                        new Ir.Related(
                            Ir.Relation.HostOf,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Aura], Controller: YouControl)))]),
                Other: true),
            Keywords: [new("Flying")],
            BaseStats: new(4, 4)));
}
