namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Base power, toughness or both becoming something: "this creature's base power and toughness become 4/2 until end of turn", "the base power and toughness of target human you control become equal to this creature's power and toughness".</summary>
/// <exampledoc>Mirkwood Meditator</exampledoc>
/// <examplecapture>this creature's base power and toughness become 4/2 until end of turn</examplecapture>
public class BaseStatsBecome : Glyph
{
    public override Nib[] Nibs => [Prop(Whose), "base", Prop(Stat), Prop(Of), Alt("become", "becomes"), Prop(Value), Prop(Duration)];

    public OneOf<ObjectPossessive, TargetPossessive, Its, DefiniteArticle?> Whose { get; set; }
    public PowerAndOrToughness Stat { get; set; }
    [Optional]
    public OfObjects Of { get; set; }
    public OneOf<PowerToughness, StatsOfObject, EqualTo> Value { get; set; }
    [Optional]
    public EffectDuration Duration { get; set; }
}
