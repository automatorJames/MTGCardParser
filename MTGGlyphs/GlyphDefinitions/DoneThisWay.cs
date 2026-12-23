namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an earlier step did, as something counted beside the plainer <see cref="AffectedThisWay"/>.</summary>
/// <exampledoc>Ancient Excavation</exampledoc>
/// <examplecapture>card drawn this way</examplecapture>
[Dependent]
public class DoneThisWay : GlyphOneOf
{
    public ControlledWhenAffected Controlled { get; set; }

    public CardsDrawnThisWay Drawn { get; set; }

    public SpellsCounteredThisWay Countered { get; set; }
}
