namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ob Nixilis, Captive Kingpin, held whole with what it means.</summary>
/// <exampledoc>Ob Nixilis, Captive Kingpin</exampledoc>
[WholeLine]
public class ObNixilisCaptiveKingpinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more opponents each lose exactly 1 life, put a +1/+1 counter on ob nixilis. exile the top card of your library. until your next end step, you may play that card"];

    // When the opponent loses exactly 1 life: a counter, then impulse-draw until your next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "LosesLife"),
        new Ir.Conditional(
            new Ir.CompareCount(new Ir.Special("ThatMuch"), Ir.Comparison.Equal, 1),
            Steps(
                new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1)),
                new Ir.Lasting(
                    new Ir.Optional(new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new())), You),
                    new Ir.UntilPhase(new("EndStep", Whose: You, Next: true))))));
}
