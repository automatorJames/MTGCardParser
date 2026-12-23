namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Preferred Selection, held whole with what it means.</summary>
/// <exampledoc>Preferred Selection</exampledoc>
[WholeLine]
public class PreferredSelectionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, look at the top two cards of your library. you may sacrifice this enchantment and pay {2}{g}{g}. if you do, put one of those cards into your hand. if you don't, put one of those cards on the bottom of your library"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.PayCost(
                    new Ir.CompoundCost(
                        [new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard)), new Ir.PayMana(["{2}", "{g}", "{g}"])]),
                    You),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]),
                        1),
                    new("Hand", You)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]),
                        1),
                    new("Library", You, "Bottom")))));
}
