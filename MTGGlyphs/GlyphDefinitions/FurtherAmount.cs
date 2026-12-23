namespace MTGGlyphs.GlyphDefinitions;

/// <summary>More amounts: damage a player has been dealt, the most one player has, a total of what was just named.</summary>
/// <exampledoc>Final Punishment</exampledoc>
/// <examplecapture>the damage already dealt to that player this turn</examplecapture>
[Dependent]
public class FurtherAmount : GlyphOneOf
{
    public DamageAlreadyDealt DamageAlreadyDealt { get; set; }

    public LifeLostByAll LifeLostByAll { get; set; }

    public TheirTotal TheirTotal { get; set; }

    public GreatestCount GreatestCount { get; set; }

    public KnownAmount? Known { get; set; }
}
