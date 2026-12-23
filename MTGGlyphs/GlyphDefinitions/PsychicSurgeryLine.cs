namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Psychic Surgery, held whole with what it means.</summary>
/// <exampledoc>Psychic Surgery</exampledoc>
[WholeLine]
public class PsychicSurgeryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent shuffles their library, you may look at the top two cards of that library. you may exile one of those cards. then put the rest on top of that library in any order"];

    // Whenever an opponent shuffles their library, you may look at top 2, exile 1, put rest on top.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.EachOpponent), "ShufflesLibrary"),
        new Ir.Optional(
            Steps(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                        2)),
                new Ir.Optional(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))]),
                            1)),
                    You),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                    new("Library", Player(Ir.PlayerKind.ThatPlayer), "Top", "AnyOrder"))),
            You));
}
