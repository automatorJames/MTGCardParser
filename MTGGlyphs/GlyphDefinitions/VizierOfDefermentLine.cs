namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vizier of Deferment, held whole with what it means.</summary>
/// <exampledoc>Vizier of Deferment</exampledoc>
[WholeLine]
public class VizierOfDefermentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, you may exile target creature if it attacked or blocked this turn. return that card to the battlefield under its owner's control at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Conditional(
                new Ir.Happened(new Ir.ObjectEvent(new Ir.Reference("#1", "it", "creature"), ["Attacked", "Blocked"]), "ThisTurn"),
                new Ir.Optional(
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
                    You)),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.ChangeZone(
                    new Ir.Reference("#1", "that card", "creature"),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its", "creature"))))));
}
