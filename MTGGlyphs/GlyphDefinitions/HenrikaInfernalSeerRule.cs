namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Henrika, Infernal Seer, held whole with what it means.</summary>
/// <exampledoc>Henrika, Infernal Seer</exampledoc>
[Fallback]
public class HenrikaInfernalSeerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{b}{b}: each creature you control with flying, deathtouch, and/or lifelink gets +1/+0 until end of turn"];

    // Any one of the three keywords.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{b}", "{b}"])],
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Flying", "Deathtouch", "Lifelink"])])),
            1,
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
