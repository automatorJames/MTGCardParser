namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Call the Coppercoats, held whole with what it means.</summary>
/// <exampledoc>Call the Coppercoats</exampledoc>
[WholeLine]
public class CallTheCoppercoatsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of target opponents. create x 1/1 white human soldier creature tokens, where x is the number of creatures those opponents control"];

    // One opponent in a two-player game.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Human", "Soldier"], ["White"], 1, 1), new Ir.Variable("X")),
            "X",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    Binding: "#2"))));
}
