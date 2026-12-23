namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jeweled Amulet, held whole with what it means.</summary>
/// <exampledoc>Jeweled Amulet</exampledoc>
[WholeLine]
public class JeweledAmuletLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: put a charge counter on this artifact. note the type of mana spent to pay this activation cost. activate only if there are no charge counters on this artifact"];

    // A charge counter, the color of the mana spent noted.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
                Steps(new Ir.PutCounters(ThisCard, new("charge", 1)), new Ir.NoteManaType())),
            new Ir.ActivationLimits([new("If", If: new Ir.HasCountersCondition(ThisCard, new("charge", 0)))])]);
}
