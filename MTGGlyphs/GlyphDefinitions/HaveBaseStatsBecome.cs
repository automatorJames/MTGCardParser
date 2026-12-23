namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Have this creature's base power and toughness become 4/2 until end of turn", after "you may".</summary>
/// <exampledoc>Mirkwood Meditator</exampledoc>
/// <examplecapture>have this creature's base power and toughness become 4/2 until end of turn</examplecapture>
public class HaveBaseStatsBecome : Glyph, IPredicate
{
    public override Nib[] Nibs => ["have", Prop(Change)];

    public BaseStatsBecome Change { get; set; }
}
