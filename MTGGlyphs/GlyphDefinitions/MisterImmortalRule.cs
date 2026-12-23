namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mister Immortal, held whole with what it means.</summary>
/// <exampledoc>Mister Immortal</exampledoc>
[Fallback]
public class MisterImmortalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{g}: return this card from your graveyard or from exile to the battlefield tapped"];

    // One ability working from the graveyard, one from exile.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility([new Ir.PayMana(["{2}", "{g}"])], new Ir.ChangeZone(ThisCard, new("Battlefield"), true)),
            new Ir.ActivationLimits([new("If", If: new Ir.IsInZone(ThisCard, new("Graveyard", You)))]),
            new Ir.ActivatedAbility([new Ir.PayMana(["{2}", "{g}"])], new Ir.ChangeZone(ThisCard, new("Battlefield"), true)),
            new Ir.ActivationLimits([new("If", If: new Ir.IsInZone(ThisCard, new("Exile")))])]);
}
