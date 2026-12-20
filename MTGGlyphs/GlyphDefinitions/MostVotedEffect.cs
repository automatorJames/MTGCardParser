namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What happens to what a vote chose: "exile each permanent with the most votes or tied for most votes", "destroy each creature with the most votes or tied for most votes".</summary>
/// <exampledoc>Council's Judgment</exampledoc>
/// <examplecapture>exile each permanent with the most votes or tied for most votes</examplecapture>
public class MostVotedEffect : Glyph
{
    public override Nib[] Nibs => [Prop(Verb), "each", Pattern("permanent|creature|card"), "with the most votes or tied for most votes", Prop(ToHand)];

    public MostVotedVerb Verb { get; set; }
    /// <summary>"Return each card with the most votes or tied for most votes to your hand".</summary>
    [Optional]
    [RegexPattern("to your hand")]
    public bool? ToHand { get; set; }
}
