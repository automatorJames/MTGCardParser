namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Agrus Kos, Eternal Soldier, held whole with what it means.</summary>
/// <exampledoc>Agrus Kos, Eternal Soldier</exampledoc>
[WholeLine]
public class AgrusKosEternalSoldierLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever agrus kos becomes the target of an ability that targets only it, you may pay {1}{r/w}. if you do, copy that ability for each other creature you control that ability could target. each copy targets a different one of those creatures. ({r/w} can be paid with either {r} or {w}"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["BecomesTarget"], Only: "OnlyTarget", By: "Ability"),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}", "{r/w}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.CopySpell(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatAbility])),
                    ForEachTarget: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))))));
}
