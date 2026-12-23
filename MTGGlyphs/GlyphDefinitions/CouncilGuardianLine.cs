namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Council Guardian, held whole with what it means.</summary>
/// <exampledoc>Council Guardian</exampledoc>
[WholeLine]
public class CouncilGuardianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["will of the council — when this creature enters, starting with you, each player votes for blue, black, red, or green. this creature gains protection from each color with the most votes or tied for most votes"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Vote(["blue", "black", "red", "green"]),
            new Ir.Conditional(
                new Ir.VoteWon("blue", true),
                new Ir.Pump(ThisCard, Keywords: [new("Protection", Parameter: "blue")])),
            new Ir.Conditional(
                new Ir.VoteWon("black", true),
                new Ir.Pump(ThisCard, Keywords: [new("Protection", Parameter: "black")])),
            new Ir.Conditional(
                new Ir.VoteWon("red", true),
                new Ir.Pump(ThisCard, Keywords: [new("Protection", Parameter: "red")])),
            new Ir.Conditional(
                new Ir.VoteWon("green", true),
                new Ir.Pump(ThisCard, Keywords: [new("Protection", Parameter: "green")]))));
}
