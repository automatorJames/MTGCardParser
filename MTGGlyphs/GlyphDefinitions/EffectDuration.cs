namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How long, or while what, an effect applies: "until end of turn", "as long as you control a forest", "for as long as {this} remains tapped", "as long as it's attacking", "as long as there are seven or more cards in your graveyard", "until this card is cast from exile", "until this creature leaves the battlefield", "during your turn".</summary>
/// <exampledoc>Kird Ape</exampledoc>
/// <examplecapture>as long as you control a forest</examplecapture>
[Dependent]
[YieldsTo(typeof(ActivationTiming))]
public class EffectDuration : Glyph
{
    public override Nib[] Nibs => [Prop(Span)];

    public OneOf<UntilPhase, ControlCondition, ForAsLongAs, WhileState, UntilCastFromExile, UntilThisLeaves, DuringPhase, UntilAnotherExiled> Span { get; set; }
}
