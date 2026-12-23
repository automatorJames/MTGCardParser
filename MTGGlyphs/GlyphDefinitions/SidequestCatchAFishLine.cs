namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sidequest: Catch a Fish, held whole with what it means.</summary>
/// <exampledoc>Sidequest: Catch a Fish // Cooking Campsite</exampledoc>
[WholeLine]
public class SidequestCatchAFishLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, look at the top card of your library. if it's an artifact or creature card, you may reveal it and put it into your hand. if you put a card into your hand this way, create a food token and transform this enchantment"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Artifact, CardType.Creature]),
                new Ir.Optional(
                    Steps(
                        new Ir.Reveal(You, new Ir.Reference("#1", "it")),
                        new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You))),
                    You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"), 1), new Ir.Transform(ThisCard)))));
}
