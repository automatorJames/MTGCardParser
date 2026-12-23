namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An amount that names no objects told apart by amounts themselves, for the places an amount bounds something: "the chosen number", "the amount of life you lost this turn", "the damage dealt this way".</summary>
/// <exampledoc>Expel the Interlopers</exampledoc>
/// <examplecapture>the chosen number</examplecapture>
[Dependent]
public class StatedAmount : GlyphOneOf
{
    public AmountThisWay ThisWay { get; set; }
    public LifeChangedAmount LifeChanged { get; set; }
    public LifeTotalValue? LifeTotalValue { get; set; }
    public KnownAmount? Known { get; set; }
    public LifePaidAsEntered LifePaidAsEntered { get; set; }
}
