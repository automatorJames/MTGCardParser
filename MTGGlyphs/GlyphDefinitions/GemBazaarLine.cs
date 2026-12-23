namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gem Bazaar, held whole with what it means.</summary>
/// <exampledoc>Gem Bazaar</exampledoc>
[WholeLine]
public class GemBazaarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add to your mana pool one mana of the color last chosen. then choose a random color"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.AddMana([new Ir.ManaChoice(new Ir.Special("OneOrMore"), "TheChosenColor")]),
            new Ir.ChooseEffect(You, ["Color"], AtRandom: true)));
}
