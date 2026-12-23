namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Keldon Firebombers, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Keldon Firebombers</exampledoc>
[Dependent]
public class KeldonFirebombersEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player sacrifices all lands they control except for three"];

    // Each player sacrifices as many lands as they control beyond three, of their choice (none with three or fewer).
    public Ir.IrNode Means => new Ir.Sacrifice(
        Player(Ir.PlayerKind.EachPlayer),
        new Ir.ObjectSelector(
            Ir.Quantifier.Count,
            new([CardType.Land], Controller: new(new Ir.Reference(null, "that player"))),
            new Ir.Arithmetic(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Land], Controller: new(new Ir.Reference(null, "that player"))))),
                "-",
                3)));
}
