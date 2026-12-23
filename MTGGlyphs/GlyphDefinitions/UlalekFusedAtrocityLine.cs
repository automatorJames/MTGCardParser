namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ulalek, Fused Atrocity, held whole with what it means.</summary>
/// <exampledoc>Ulalek, Fused Atrocity</exampledoc>
[WholeLine]
public class UlalekFusedAtrocityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an eldrazi spell, you may pay {c}{c}. if you do, copy all spells you control, then copy all other activated and triggered abilities you control. you may choose new targets for the copies. (mana abilities can't be copied"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CreatureType.Eldrazi]))),
        Steps(
            Steps(),
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{c}", "{c}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], Controller: YouControl))),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopies]))),
                        You),
                    new Ir.CopySpell(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([StackAbilityKind.ActivatedOrTriggeredAbility], Controller: YouControl),
                            Other: true)),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopies]))),
                        You)))));
}
