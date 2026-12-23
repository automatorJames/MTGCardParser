namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lightstall Inquisitor, held whole with what it means.</summary>
/// <exampledoc>Lightstall Inquisitor</exampledoc>
[WholeLine]
public class LightstallInquisitorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each opponent exiles a card from their hand and may play that card for as long as it remains exiled. each spell cast this way costs {1} more to cast. each land played this way enters tapped"];

    // The opponent exiles a card from hand and may play it while it stays exiled: as a spell for {1} more, as a land entering tapped.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))))),
            new Ir.PlayCard(
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled"))),
                Extra: new Ir.PayMana(["{1}"]),
                LandsEnterTapped: true)));
}
