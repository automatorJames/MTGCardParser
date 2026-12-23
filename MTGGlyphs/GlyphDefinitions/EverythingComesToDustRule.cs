namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Everything Comes to Dust, held whole with what it means.</summary>
/// <exampledoc>Everything Comes to Dust</exampledoc>
[Fallback]
public class EverythingComesToDustRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all creatures except those that share a creature type with a creature that convoked this spell, all artifacts, and all enchantments"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Exile(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.SharesCharacteristic(
                                    "CreatureType",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Convoked, ThisCard)])),
                                    true)])),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact])),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment]))])));
}
