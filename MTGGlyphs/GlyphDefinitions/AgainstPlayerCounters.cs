namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic against the counters a player has: "with mana value greater than the number of experience counters you have".</summary>
/// <exampledoc>Mizzix of the Izmagnus</exampledoc>
/// <examplecapture>with mana value greater than the number of experience counters you have</examplecapture>
[Dependent]
public class AgainstPlayerCounters : Glyph
{
    public override Nib[] Nibs => ["with", Prop(Characteristic), Prop(Comparison), "than the number of", Prop(Counter), "counters you have"];

    public Characteristic Characteristic { get; set; }
    public Comparison Comparison { get; set; }
    public CounterType Counter { get; set; }
}
