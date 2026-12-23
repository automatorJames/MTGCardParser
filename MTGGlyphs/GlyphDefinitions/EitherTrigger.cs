namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One effect on either of two events joined by "or", each with a subject of its own or the second with the first one's: "whenever a player casts a spell or a creature attacks, …", "whenever this creature attacks or becomes the target of a spell, …".</summary>
/// <exampledoc>Norin the Wary</exampledoc>
/// <examplecapture>whenever a player casts a spell or a creature attacks, exile {this}</examplecapture>
[YieldsTo(typeof(PermanentEventTrigger))]
public class EitherTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(First), Pattern(",? or"), Prop(Second), ",", Prop(Effect)];

    public OneOf<PermanentDoes, PlayerCasts, PlayerPlaysLand, PlayerEvent> First { get; set; }

    public OneOf<PermanentDoes, PlayerCasts, PlayerEvent, BecomesTargetOf, CastsSpellToo, ActivatesToo, PermanentEvent?> Second { get; set; }

    public DynamicGlyph Effect { get; set; }
}
