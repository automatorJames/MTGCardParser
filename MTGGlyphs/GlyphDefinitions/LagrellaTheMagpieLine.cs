namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lagrella, the Magpie, held whole with what it means.</summary>
/// <exampledoc>Lagrella, the Magpie</exampledoc>
[WholeLine]
public class LagrellaTheMagpieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when lagrella enters, exile any number of other target creatures controlled by different players until lagrella leaves the battlefield. when an exiled card enters under your control this way, put two +1/+1 counters on it"];

    // Exiled until Lagrella leaves; the ones you own come back with two +1/+1 counters.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [CountSuffix.Other], With: [new Ir.SharedController("DifferentPlayers")]),
                    new Ir.Special("AnyNumber"),
                    Binding: "#2")),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.Reference("#2", "the exiled cards"),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], [Ir.AffectedThisWay.ReturnedThisWay], new(You, "Own"))),
                        new("+1/+1", 2))))));
}
