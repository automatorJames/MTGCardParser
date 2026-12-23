namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Skyblade's Boon, held whole with what it means.</summary>
/// <exampledoc>Skyblade's Boon</exampledoc>
[WholeLine]
public class SkybladesBoonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{w}: return ", Nib.This, " to its owner's hand. activate only if ", Nib.This, " is on the battlefield or in your graveyard"];

    // The same ability on the battlefield and, limited to its graveyard, from there.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{2}", "{w}"])],
                new Ir.ChangeZone(
                    ThisCard,
                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{2}", "{w}"])],
                new Ir.ChangeZone(
                    ThisCard,
                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
            new Ir.ActivationLimits([new("If", If: new Ir.IsInZone(ThisCard, new("Graveyard", You)))])]);
}
