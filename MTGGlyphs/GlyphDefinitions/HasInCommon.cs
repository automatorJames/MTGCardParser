namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether something has something in common with another, said after the effect it is a condition of: "it shares a color with a creature you control", "it has the same name as a card in your graveyard".</summary>
/// <exampledoc>Jaded Response</exampledoc>
/// <examplecapture>it shares a color with a creature you control</examplecapture>
[Dependent]
public class HasInCommon : GlyphOneOf
{
    public SharesTraitCondition Shares { get; set; }
    public SharesCharacteristicWith HasTheSame { get; set; }
}
