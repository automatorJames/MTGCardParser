namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gideon's Triumph, held whole with what it means.</summary>
/// <exampledoc>Gideon's Triumph</exampledoc>
[WholeLine]
public class GideonsTriumphLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent sacrifices a creature of their choice that attacked or blocked this turn. if you control a gideon planeswalker, that player sacrifices two of those creatures of their choice instead"];

    // GideonsTriumphRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.Controls(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], [PlaneswalkerType.Gideon]))),
            new Ir.Instead(
                new Ir.Sacrifice(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Creature],
                            Controller: new(Player(Ir.PlayerKind.ThatPlayer)),
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Happened(
                                        new Ir.EitherEvent(
                                            [new Ir.ObjectEvent(null, ["Attacked"]), new Ir.ObjectEvent(null, ["Blocked"])]),
                                        "ThisTurn"))]),
                        2))),
            new Ir.Sacrifice(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [CardType.Creature],
                        Controller: new(Player(Ir.PlayerKind.ThatPlayer)),
                        With: [
                            new Ir.Satisfying(
                                new Ir.Happened(
                                    new Ir.EitherEvent(
                                        [new Ir.ObjectEvent(null, ["Attacked"]), new Ir.ObjectEvent(null, ["Blocked"])]),
                                    "ThisTurn"))]),
                    1))));
}
