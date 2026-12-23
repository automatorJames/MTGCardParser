namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Melira, the Living Cure, held whole with what it means.</summary>
/// <exampledoc>Melira, the Living Cure</exampledoc>
[WholeLine]
public class MeliraTheLivingCureLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile melira: choose another target creature or artifact. when it's put into a graveyard this turn, return that card to the battlefield under its owner's control"];

    // Literals MeliraTheLivingCureRule2, MeliraTheLivingCureRule3.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.Exile(ThisCard))],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature, CardType.Artifact]),
                        Other: true,
                        Binding: "#1")]),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.ObjectEvent(new Ir.Reference("#1", "it"), ["IsPutIntoAGraveyard"]),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
                new Ir.ThisTurn())));
}
