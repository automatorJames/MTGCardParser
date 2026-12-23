namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What follows on what the step before did, its targets chosen once that is done: "when you discard a card this way, destroy target …", "when you sacrifice one or more zombies this way, …".</summary>
/// <exampledoc>Nyssa of Traken</exampledoc>
/// <examplecapture>when you sacrifice one or more artifacts this way, tap up to that many target creatures and draw that many cards</examplecapture>
public class WhenDoneThisWay : Glyph
{
    public override Nib[] Nibs => ["when", Prop(Done), "this way,", Prop(Effect)];

    public OneOf<YouGiveUpSome, DoneWord?> Done { get; set; }

    public DynamicGlyph Effect { get; set; }
}
