namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Squee, the Immortal, held whole with what it means.</summary>
/// <exampledoc>Squee, the Immortal</exampledoc>
[WholeLine]
public class SqueeTheImmortalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this card from your graveyard or from exile"];

    // One MayPlayFrom per zone.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.EffectLine(new Ir.Optional(new Ir.MayPlayFrom(You, [new("Cast", ThisCard)], new("Graveyard", You)), You)),
            new Ir.EffectLine(new Ir.Optional(new Ir.MayPlayFrom(You, [new("Cast", ThisCard)], new("Exile")), You))]);
}
