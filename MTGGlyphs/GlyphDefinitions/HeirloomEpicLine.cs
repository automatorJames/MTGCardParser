namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Heirloom Epic, held whole with what it means.</summary>
/// <exampledoc>Heirloom Epic</exampledoc>
[WholeLine]
public class HeirloomEpicLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: draw a card. for each mana in this ability's activation cost, you may tap an untapped creature you control rather than pay that mana. activate only as a sorcery"];

    // {4}, {T} with convoke: draw a card. Activate only as a sorcery.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility([new Ir.PayMana(["{4}"]), new Ir.TapSelf()], new Ir.Draw(You, 1)),
            new Ir.ActivationLimits([new("SorcerySpeed"), new("Convoke")])]);
}
