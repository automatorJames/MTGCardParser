namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent losing the last of its counters, as a trigger's event: "the last ore counter is removed from this aura", "you remove the last intervention counter from this enchantment".</summary>
/// <exampledoc>Orcish Mine</exampledoc>
/// <examplecapture>the last ore counter is removed from this aura</examplecapture>
[Dependent]
public class LastCounterIsRemoved : Glyph
{
    public override Nib[] Nibs => [Alt("the last", "you remove the last"), Prop(Kind), Alt("counter is removed from", "counter from"), Prop(From)];

    public CounterType Kind { get; set; }

    public OneOf<ThisCreature, This> From { get; set; }
}
