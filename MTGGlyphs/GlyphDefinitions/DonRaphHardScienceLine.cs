namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Don &amp; Raph, Hard Science, held whole with what it means.</summary>
/// <exampledoc>Don &amp; Raph, Hard Science</exampledoc>
[WholeLine]
public class DonRaphHardScienceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever don & raph attack, the next noncreature spell you cast this turn has affinity for artifacts. (it costs {1} less to cast for each artifact you control"];

    // The next noncreature spell you cast this turn costs {1} less for each artifact you control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.Next, SpellTurnScope.ThisTurn, Not(CardType.Creature)],
                    With: [new Ir.CastBy(You, "Cast", ThisTurn: true)])),
            new(["{1}"]),
            "Less",
            "Cast",
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)))));
}
