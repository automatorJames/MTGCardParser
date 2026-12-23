namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Cryptic Spires, held whole with what it means.</summary>
/// <exampledoc>Cryptic Spires</exampledoc>
[Fallback]
public class CrypticSpiresSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of either of the circled colors"];

    // The game leaves the two circled.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AddMana(
            [
                new Ir.ManaAmount(["{w}"]),
                new Ir.ManaAmount(["{u}"]),
                new Ir.ManaAmount(["{b}"]),
                new Ir.ManaAmount(["{r}"]),
                new Ir.ManaAmount(["{g}"])]));
}
