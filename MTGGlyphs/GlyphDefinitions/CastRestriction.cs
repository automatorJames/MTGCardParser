namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A restriction on when a spell may be cast: "cast this spell only during the declare blockers step", "cast this spell only during your declare attackers step", "cast this spell only if you control a snow land", "cast this spell only during the declare attackers step and only if you've been attacked this step". Its timings are the same <see cref="ActivationTiming"/> activation restrictions use.</summary>
/// <exampledoc>False Orders</exampledoc>
/// <examplecapture>cast this spell only during the declare blockers step</examplecapture>
public class CastRestriction : Glyph
{
    public override Nib[] Nibs => ["cast this spell only", Prop(Timings)];

    public OneOf<TurnWindow, ManyOf<ActivationTiming>, ActivationTiming> Timings { get; set; }
}
