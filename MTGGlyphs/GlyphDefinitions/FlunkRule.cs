namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Flunk, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Flunk</exampledoc>
[Fallback]
public class FlunkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature gets -x/-x until end of turn, where x is 7 minus the number of cards in that creature's controller's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                new Ir.Negated(new Ir.Variable("X")),
                new Ir.Negated(new Ir.Variable("X")),
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            "X",
            new Ir.Arithmetic(
                7,
                "Minus",
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            Zone: new(
                                "Hand",
                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature")))))))));
}
