namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Raiding Party, held whole with what it means.</summary>
/// <exampledoc>Raiding Party</exampledoc>
[WholeLine]
public class RaidingPartyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice an orc: each player may tap any number of untapped white creatures they control. for each creature tapped this way, that player chooses up to two plains. then destroy all plains that weren't chosen this way by any player"];

    // Each player taps white creatures to save two Plains apiece; the other Plains are destroyed.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Orc]), Binding: "#1")))],
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                Steps(
                    new Ir.Tap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Creature], [TapState.Untapped, ManaColor.White], new(new Ir.Reference(null, "they"))),
                            new Ir.Special("AnyNumber"),
                            Binding: "#2")),
                    new Ir.ChooseCards(
                        You,
                        new Ir.Scaled(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([CardType.Creature], [Ir.AffectedThisWay.TappedThisWay]))),
                            "Twice"),
                        new([LandType.Plains]),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([LandType.Plains])),
                        true))),
            new Ir.Destroy(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([LandType.Plains], [new("Chosen", true, "AffectedThisWay")])))));
}
