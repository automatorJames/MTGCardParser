namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shirei, Shizo's Caretaker, held whole with what it means.</summary>
/// <exampledoc>Shirei, Shizo's Caretaker</exampledoc>
[WholeLine]
public class ShireiShizosCaretakerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature with power 1 or less is put into your graveyard from the battlefield, you may return that card to the battlefield at the beginning of the next end step if shirei is still on the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], With: [new Ir.CharacteristicBound(["Power"], 1, Ir.Comparison.LessOrEqual)]),
                Binding: "#1"),
            ["IsPutIntoAGraveyardFromTheBattlefield"],
            ZoneOwner: You),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
            new Ir.Conditional(
                new Ir.IsInZone(ThisCard, new("Battlefield")),
                new Ir.Optional(
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Battlefield")),
                    You))));
}
