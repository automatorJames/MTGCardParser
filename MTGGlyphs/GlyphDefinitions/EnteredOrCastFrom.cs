namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where a permanent came from, whether put onto the battlefield or cast: "it entered from your graveyard or you cast it from your graveyard", "one or more of them entered from exile or was cast from exile", "they entered or were cast from a graveyard".</summary>
/// <exampledoc>Prized Amalgam</exampledoc>
/// <examplecapture>it entered from your graveyard or you cast it from your graveyard</examplecapture>
[Dependent]
public class EnteredOrCastFrom : Glyph
{
    public override Nib[] Nibs => [Prop(Who), "entered", Prop(EnteredFrom), "or", Alt("you cast it", "was cast", "were cast"), Prop(CastFrom)];

    public OneOf<It, They, ThatCard, OneOrMoreOfThem> Who { get; set; }

    [Optional]
    public FromZone EnteredFrom { get; set; }

    public FromZone CastFrom { get; set; }
}
