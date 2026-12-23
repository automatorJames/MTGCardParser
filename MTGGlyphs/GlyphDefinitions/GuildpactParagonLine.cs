namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guildpact Paragon, held whole with what it means.</summary>
/// <exampledoc>Guildpact Paragon</exampledoc>
[WholeLine]
public class GuildpactParagonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell that's exactly two colors, look at the top six cards of your library. you may reveal a card that's exactly two colors from among them and put it into your hand. put the rest on the bottom of your library in a random order"];

    // Back face of Invasion of Ravnica // Guildpact Paragon using ColorCount.ExactlyTwo.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [new("ExactlyTwo", Vocabulary: "ColorCount")]))),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    6)),
            new Ir.Optional(
                Steps(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [new("ExactlyTwo", Vocabulary: "ColorCount")],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                            1)),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You))),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
