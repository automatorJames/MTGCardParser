namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ghost of Ramirez DePietro, held whole with what it means.</summary>
/// <exampledoc>Ghost of Ramirez DePietro</exampledoc>
[WholeLine]
public class GhostOfRamirezDepietroLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " deals combat damage to a player, choose up to one target card in a graveyard that was discarded or put there from a library this turn. put that card into its owner's hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Or(
                                        [
                                            new Ir.Happened(new Ir.ObjectEvent(null, ["Discarded"]), "ThisTurn"),
                                            new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheLibrary"]), "ThisTurn")]))],
                            Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                        1,
                        true,
                        Binding: "#1")]),
            new Ir.ChangeZone(
                new Ir.Reference("#1", "that card"),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))));
}
