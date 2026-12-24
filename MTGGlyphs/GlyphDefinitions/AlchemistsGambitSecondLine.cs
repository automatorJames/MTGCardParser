namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alchemist's Gambit, held whole with what it means.</summary>
/// <exampledoc>Alchemist's Gambit</exampledoc>
[WholeLine]
public class AlchemistsGambitSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["take an extra turn after this one. during that turn, damage can't be prevented"];

    // The cleaved reading: the extra turn without the loss at its end step.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(new Ir.ExtraTurn(You, true), new Ir.DamageCantBePrevented(Duration: new Ir.DuringPhase(new("Turn", Next: true)))));
}
