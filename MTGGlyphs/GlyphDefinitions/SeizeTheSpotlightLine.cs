namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Seize the Spotlight, held whole with what it means.</summary>
/// <exampledoc>Seize the Spotlight</exampledoc>
[WholeLine]
public class SeizeTheSpotlightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent chooses fame or fortune. for each player who chose fame, gain control of a creature that player controls until end of turn. untap those creatures and they gain haste until end of turn. for each player who chose fortune, you draw a card and create a treasure token"];

    // The one opponent picks which.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChoiceOf(
            [
                Steps(
                    new Ir.GainControl(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#1"),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Untap(new Ir.Reference("#1", "those creatures")),
                    new Ir.Pump(
                        new Ir.Reference("#1", "they"),
                        Keywords: [new("Haste")],
                        Duration: new Ir.UntilPhase(new("EndOfTurn")))),
                Steps(new Ir.Draw(You, 1), new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1))],
            Chooser: Player(Ir.PlayerKind.EachOpponent)));
}
