namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Doomsday Excruciator, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Doomsday Excruciator</exampledoc>
[Dependent]
public class DoomsdayExcruciatorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it was cast, each player exiles all but the bottom six cards of their library face down"];

    // Exiles top (library.Count - 6) cards of each player's library face down if cast.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.WasCastWith(ThisCard, "Cast"),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Arithmetic(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Library", You)))),
                        "Minus",
                        6)),
                Manner: "FaceDown")));
}
