namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An effect delayed to a later point in the turn: "destroy {this} at the beginning of the next end step", "destroy that creature at the beginning of the next end step". Also a predicate, so it can lead an "and" pair ("return it … at the beginning of the next end step and you skip your next draw step").</summary>
/// <exampledoc>Rocket Launcher</exampledoc>
/// <examplecapture>destroy {this} at the beginning of the next end step</examplecapture>
// (After what has a frame of its own: "{g}, sacrifice this creature: create … at the beginning of the next end step" is an ability with a cost.)
[YieldsTo(typeof(Glyph), typeof(TriggeredAbility))]
public class DelayedEffect : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Effect), Prop(When)];

    public DynamicGlyph Effect { get; set; }
    public AtOrUntilPlayerPhase When { get; set; }
}
