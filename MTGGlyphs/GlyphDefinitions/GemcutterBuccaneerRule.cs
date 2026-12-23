namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gemcutter Buccaneer, held whole with what it means.</summary>
/// <exampledoc>Gemcutter Buccaneer</exampledoc>
[Fallback]
public class GemcutterBuccaneerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["treasures you control are equipment in addition to their other types and have \"equipped creature gets +2/+0,\" equip pirate {1}, and equip {3}"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Animate(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Treasure], Controller: YouControl)),
                    Subtypes: ["Equipment"],
                    InAddition: true)),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Treasure], Controller: YouControl)),
                    new Ir.StaticAbility(
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                            2,
                            0)))),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Treasure], Controller: YouControl)),
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{1}"])],
                        new Ir.Attach(
                            ThisCard,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature], [CreatureType.Pirate], YouControl)))),
                    Limits: new([new("SorcerySpeed")]))),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Treasure], Controller: YouControl)),
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{3}"])],
                        new Ir.Attach(
                            ThisCard,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl)))),
                    Limits: new([new("SorcerySpeed")])))]);
}
