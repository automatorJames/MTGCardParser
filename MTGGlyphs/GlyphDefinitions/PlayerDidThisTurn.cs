namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player having done (or not done) something earlier this turn, as a condition: "you didn't cast a spell this turn", "that player didn't cast a creature spell this turn", "an opponent gained life this turn", "you played a land this turn", "you haven't cast a spell from your hand this turn", "you've cast another blue spell this turn", "you discarded a card this turn", "you attacked with two or more creatures this turn", "you've cast both a creature spell and a noncreature spell this turn" (each of them).</summary>
/// <exampledoc>Predatory Advantage</exampledoc>
/// <examplecapture>that player didn't cast a creature spell this turn</examplecapture>
[Dependent]
[YieldsTo(typeof(GameState))]
public class PlayerDidThisTurn : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Prop(Action), Prop(What), Prop(FromHand), Prop(Turn)];

    public OneOf<WhichPlayer?, PlayerReference, PerfectSubject?, TheyPlayer> Player { get; set; }
    public PastPlayerAction Action { get; set; }
    [Optional]
    public OneOf<BothSpells, IndefiniteSpell, IndefinitePermanent, PermanentsThreshold, WantedCards> What { get; set; }
    [RegexPattern("from (your|their) hand")]
    public bool FromHand { get; set; }
    public TurnSpan Turn { get; set; }
}
