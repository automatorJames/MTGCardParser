namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Meteor Crater, held whole with what it means.</summary>
/// <exampledoc>Meteor Crater</exampledoc>
[WholeLine]
public class MeteorCraterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose a color of a permanent you control. add one mana of that color"];

    // The colour must be one of a permanent you control (not enforced)
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AddMana(
            [
                new Ir.ManaChoice(
                    1,
                    "AnyColorAmong",
                    Producer: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl)))]));
}
