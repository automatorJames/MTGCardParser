namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vislor Turlough, held whole with what it means.</summary>
/// <exampledoc>Vislor Turlough</exampledoc>
[WholeLine]
public class VislorTurloughLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["deal with the black guardian — when ", Nib.This, " enters, you may have an opponent gain control of it. if you do, it's goaded for as long as they control it"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "DealWithTheBlackGuardian",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            Steps(
                new Ir.Optional(new Ir.GainControl(Player(Ir.PlayerKind.EachOpponent), ThisCard), You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.KeywordAction([new("Goad", Parameter: "WhileTheyControlIt")], Objects: ThisCard)))));
}
