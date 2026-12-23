namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dog Umbra, held whole with what it means.</summary>
/// <exampledoc>Dog Umbra</exampledoc>
[WholeLine]
public class DogUmbraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as another player controls enchanted creature, it can't attack or block. otherwise, this aura has umbra armor. (if enchanted creature would be destroyed, instead remove all damage from it and destroy this aura"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    ["Attack", "Block"]),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    true)),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("TotemArmor")]),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))))]);
}
