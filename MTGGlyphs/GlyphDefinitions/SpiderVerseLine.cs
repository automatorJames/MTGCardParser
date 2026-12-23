namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spider-Verse, held whole with what it means.</summary>
/// <exampledoc>Spider-Verse</exampledoc>
[WholeLine]
public class SpiderVerseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell from anywhere other than your hand, you may copy it. if you do, you may choose new targets for the copy. if the copy is a permanent spell, it gains haste. do this only once each turn"];

    // Copy a spell cast from elsewhere than your hand, a permanent spell's copy with haste.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.Satisfying(new Ir.Not(new Ir.WasCast(new Ir.Reference(null, "it"), null, new("Hand", You))))]))),
                Steps(
                    new Ir.Optional(new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.It]))), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        Steps(
                            new Ir.Pump(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy], [CardType.Permanent])),
                                Keywords: [new("Haste")]),
                            new Ir.Optional(
                                new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                                You))))),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
