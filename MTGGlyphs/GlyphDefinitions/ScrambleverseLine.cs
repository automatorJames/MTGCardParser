namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scrambleverse, held whole with what it means.</summary>
/// <exampledoc>Scrambleverse</exampledoc>
[WholeLine]
public class ScrambleverseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each nonland permanent, choose a player at random. then each player gains control of each permanent for which they were chosen. untap those permanents"];

    // For each nonland permanent, choose a player at random to gain control of it, then untap those permanents.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                new Ir.PlayerSelector(Ir.PlayerKind.AnyPlayer, Binding: "#random"),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], [Not(CardType.Land)]))),
            new Ir.Untap(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent])))));
}
