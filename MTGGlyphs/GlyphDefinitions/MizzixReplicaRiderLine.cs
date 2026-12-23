namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mizzix, Replica Rider, held whole with what it means.</summary>
/// <exampledoc>Mizzix, Replica Rider</exampledoc>
[WholeLine]
public class MizzixReplicaRiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell from anywhere other than your hand, you may pay {1}{u/r}. if you do, copy that spell and you may choose new targets for the copy. if the copy is a permanent spell, it gains haste and \"at the beginning of your end step, sacrifice this permanent.\" (a copy of a permanent spell becomes a token"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CastFrom.AnywhereButHand]))),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}", "{u/r}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])), NewTargets: true),
                    new Ir.Pump(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy], [CardType.Permanent])),
                        Keywords: [new("Haste")]),
                    new Ir.GrantAbility(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy], [CardType.Permanent])),
                        new Ir.TriggeredAbility(
                            new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
                            new Ir.Sacrifice(You, ThisCard)))))));
}
