namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Throne of Eldraine, held whole with what it means.</summary>
/// <exampledoc>Throne of Eldraine</exampledoc>
[WholeLine]
public class ThroneOfEldraineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: draw two cards. spend only mana of the chosen color to activate this ability"];

    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{3}"], ChosenColorOnly: true), new Ir.TapSelf()], new Ir.Draw(You, 2));
}
