namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent that stays tapped: "enchanted creature loses all abilities and can't become untapped", "that creature can't become untapped for as long as you control {this}".</summary>
/// <exampledoc>Frozen in Ice</exampledoc>
/// <examplecapture>can't become untapped</examplecapture>
[Dependent]
public class CantBecomeUntapped : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["can't become untapped", Prop(Duration)];

    [Optional]
    public EffectDuration Duration { get; set; }
}
