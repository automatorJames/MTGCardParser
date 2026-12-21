namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"your choice of a reach, menace, trample, or haste counter": one counter whose kind is chosen from a list of kinds named once before "counter", as it's put.</summary>
/// <exampledoc>Owen Grady, Raptor Trainer</exampledoc>
/// <examplecapture>your choice of a menace, trample, or lifelink counter</examplecapture>
[Dependent]
public class ChoiceOfCounterKinds : Glyph
{
    public override Nib[] Nibs => ["your choice of a", Prop(Kinds), "counter"];

    public ManyOf<CounterType?> Kinds { get; set; }
}
