namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Possibility Technician, held whole with what it means.</summary>
/// <exampledoc>Possibility Technician</exampledoc>
[WholeLine]
public class PossibilityTechnicianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature or another kavu you control enters, exile the top card of your library. for as long as that card remains exiled, you may play it if you control a kavu"];

    // Fiend of the Shadows' shape, the permission held while the card stays exiled and used only while you control a kavu (PlayCard.If).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Kavu], Controller: YouControl), Other: true)],
                Ir.Connective.Or),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1)),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled"))),
                    If: new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Kavu])))),
                You)));
}
