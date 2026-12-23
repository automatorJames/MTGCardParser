namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Bludgeon Brawl, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bludgeon Brawl</exampledoc>
[Fallback]
public class BludgeonBrawlRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each noncreature, non-equipment artifact is an equipment with equip {x} and \"equipped creature gets +x/+0,\" where x is that artifact's mana value"];

    // Each noncreature, non-equipment artifact is an equipment with equip {X} and equipped creature gets +X/+0, X its mana value.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.BecomesAspect(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Artifact], [Not(CardType.Creature), Not(CreatureType.Equipment)])),
                    [CreatureType.Equipment],
                    true)),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Artifact], [Not(CardType.Creature), Not(CreatureType.Equipment)])),
                    new Ir.ActivatedAbility(
                        [new Ir.PayGenericMana(new Ir.CharacteristicOf(ThisCard, "ManaValue"))],
                        new Ir.Attach(
                            ThisCard,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl)))),
                    Limits: new([new("SorcerySpeed")]))),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Binding: "#1"),
                    1,
                    0,
                    PerEach: new Ir.TotalOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Artifact],
                                [Not(CardType.Creature), new("Equipment", true, "PrintedSubtype")],
                                With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it", "creature"))])),
                        "ManaValue")))]);
}
