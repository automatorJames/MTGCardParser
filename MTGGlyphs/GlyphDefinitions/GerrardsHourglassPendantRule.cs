namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gerrard's Hourglass Pendant, held whole with what it means.</summary>
/// <exampledoc>Gerrard's Hourglass Pendant</exampledoc>
[Fallback]
public class GerrardsHourglassPendantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}, exile ", Nib.This, ": return to the battlefield tapped all artifact, creature, enchantment, and land cards in your graveyard that were put there from the battlefield this turn"];

    // As Faith's Reward, tapped.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    With: [
                        new Ir.QualifierChoice([CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Land]),
                        new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                    Zone: new("Graveyard", You))),
            new("Battlefield"),
            true));
}
