namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Titania, Voice of Gaea, held whole with what it means.</summary>
/// <exampledoc>Titania, Voice of Gaea // Titania, Gaea Incarnate</exampledoc>
[WholeLine]
public class TitaniaVoiceOfGaeaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if there are four or more land cards in your graveyard and you both own and control titania, voice of gaea and a land named argoth, sanctum of nature, exile them, then meld them into titania, gaea incarnate"];

    // Meld (rules 701.42, 712): the condition is an intervening if, checked as the ability triggers and again as it resolves; the Meld effect exiles this and the partner, then puts them onto the battlefield as one permanent showing the melded face (the back face both halves share, Game.MeldPair).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Graveyard", You)))),
                        Ir.Comparison.GreaterOrEqual,
                        4),
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(Controller: new(You, "BothOwnAndControl"), With: [new Ir.Related(Ir.Relation.Is, ThisCard)]))),
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Land],
                                Controller: new(You, "BothOwnAndControl"),
                                With: [new Ir.Named("argoth, sanctum of nature")])))]),
            new Ir.Meld(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CardType.Land],
                        Controller: new(You, "BothOwnAndControl"),
                        With: [new Ir.Named("argoth, sanctum of nature")])),
                "titania, gaea incarnate")),
        new Ir.And(
            [
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Graveyard", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(Controller: new(You, "BothOwnAndControl"), With: [new Ir.Related(Ir.Relation.Is, ThisCard)]))),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            Controller: new(You, "BothOwnAndControl"),
                            With: [new Ir.Named("argoth, sanctum of nature")])))]));
}
