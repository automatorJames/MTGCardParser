namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Boldwyr Heavyweights, held whole with what it means.</summary>
/// <exampledoc>Boldwyr Heavyweights</exampledoc>
[WholeLine]
public class BoldwyrHeavyweightsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each opponent may search their library for a creature card and put it onto the battlefield. then each player who searched their library this way shuffles"];

    // 'Put it onto the battlefield' was lowered as this creature put onto the battlefield by each opponent, so it changed sides and triggered again without end. Veteran Explorer's form: each opponent may search, what they found enters under their control, and those who searched shuffle.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            Player(Ir.PlayerKind.EachOpponent),
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CardType.Creature], Zone: new("Library")), 1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield")),
            Ending: new Ir.Shuffle(),
            Optional: true));
}
