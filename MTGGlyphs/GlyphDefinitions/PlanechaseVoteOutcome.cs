namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The outcomes of the Planechase vote: "if planeswalk gets more votes, planeswalk", "if chaos gets more votes or the vote is tied, chaos ensues". Without a planar deck neither does anything.</summary>
/// <exampledoc>Path of the Animist</exampledoc>
/// <examplecapture>if chaos gets more votes or the vote is tied, chaos ensues</examplecapture>
public class PlanechaseVoteOutcome : Glyph
{
    public override Nib[] Nibs => [Alt("if planeswalk gets more votes, planeswalk", "if chaos gets more votes or the vote is tied, chaos ensues")];
}
