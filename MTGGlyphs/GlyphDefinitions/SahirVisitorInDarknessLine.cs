namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sahir, Visitor in Darkness, held whole with what it means.</summary>
/// <exampledoc>Sahir, Visitor in Darkness</exampledoc>
[WholeLine]
public class SahirVisitorInDarknessLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a source you control deals exactly 1 damage to you and whenever a spell or ability you control causes you to lose exactly 1 life, put a +1/+1 counter on sahir. if this is the second time this ability has resolved this turn, draw a card"];

    // Life lost to damage is the first event only; the second is life an effect has you lose.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl)),
                    ["DealsDamageToYou"],
                    Exactly: 1),
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl)),
                    ["CausesYouToLoseLife"],
                    Exactly: 1)]),
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.Conditional(new Ir.AbilityResolvedNthTime("Second"), new Ir.Draw(You, 1))));
}
