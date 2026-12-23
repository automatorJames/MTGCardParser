namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Wedding of River Song, held whole with what it means.</summary>
/// <exampledoc>The Wedding of River Song</exampledoc>
[WholeLine]
public class TheWeddingOfRiverSongLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw two cards, then you may exile a nonland card from your hand with a number of time counters on it equal to its mana value. then target opponent does the same. cards exiled this way that don't have suspend gain suspend"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(You, 2),
            new Ir.Optional(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Hand", You)),
                        1,
                        Binding: "#5")),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.PutCounters(
                        new Ir.Reference("#5", "it"),
                        new("time", new Ir.CharacteristicOf(new Ir.Reference("#5", "its"), "ManaValue"))),
                    new Ir.Conditional(
                        new Ir.HasKeywordsCondition(new Ir.Reference("#5", "it"), ["Suspend"], true),
                        new Ir.Pump(new Ir.Reference("#5", "it"), Keywords: [new("Suspend")])))),
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                Steps(
                    new Ir.Draw(You, 2),
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Hand", You)),
                                1,
                                Binding: "#5")),
                        You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        Steps(
                            new Ir.PutCounters(
                                new Ir.Reference("#5", "it"),
                                new("time", new Ir.CharacteristicOf(new Ir.Reference("#5", "its"), "ManaValue"))),
                            new Ir.Conditional(
                                new Ir.HasKeywordsCondition(new Ir.Reference("#5", "it"), ["Suspend"], true),
                                new Ir.Pump(new Ir.Reference("#5", "it"), Keywords: [new("Suspend")]))))))));
}
