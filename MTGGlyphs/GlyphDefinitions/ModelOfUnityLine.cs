namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Model of Unity, held whole with what it means.</summary>
/// <exampledoc>Model of Unity</exampledoc>
[WholeLine]
public class ModelOfUnityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever players finish voting, you and each opponent who voted for a choice you voted for may scry 2"];

    // Handwritten: "you and each opponent who voted for a choice you voted for may scry 2" as you may scry 2, then each such opponent may.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("PlayersFinishVoting"),
        Steps(
            new Ir.Optional(new Ir.KeywordAction([new("Scry", 2)]), You),
            new Ir.Optional(
                new Ir.PlayerDoes(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new(
                            [Ir.ObjectKind.Player],
                            [PlayerIdentity.Opponent],
                            With: [new Ir.Satisfying(new Ir.VotedLikeYou(new Ir.Reference(null, "who"), true))])),
                    new Ir.KeywordAction([new("Scry", 2)])),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [Ir.ObjectKind.Player],
                        [PlayerIdentity.Opponent],
                        With: [new Ir.Satisfying(new Ir.VotedLikeYou(new Ir.Reference(null, "who"), true))])))));
}
