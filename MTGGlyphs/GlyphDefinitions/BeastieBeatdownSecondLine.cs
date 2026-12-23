namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Beastie Beatdown, held whole with what it means.</summary>
/// <exampledoc>Beastie Beatdown</exampledoc>
[WholeLine]
public class BeastieBeatdownSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the creature you control deals damage equal to its power to the creature an opponent controls"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            new Ir.Reference("#1", "the creature you control"),
            [
                new(
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "the creature you control"), "Power"),
                    new Ir.Reference("#2", "the creature an opponent controls"))]));
}
