namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Countering a whole group on the stack: "counter all abilities your opponents control", "counter all abilities", "counter all spells your opponents control".</summary>
/// <exampledoc>Kadena's Silencer</exampledoc>
/// <examplecapture>counter all abilities your opponents control</examplecapture>
public class CounterAll : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["counter all", Alt("abilities", "spells"), Prop(Controller)];

    [Optional]
    public ControlledBy Controller { get; set; }
}
