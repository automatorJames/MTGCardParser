namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ogre Battlecaster, held whole with what it means.</summary>
/// <exampledoc>Ogre Battlecaster</exampledoc>
[WholeLine]
public class OgreBattlecasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, you may cast target instant or sorcery card from your graveyard by paying {r}{r} in addition to its other costs. if that spell would be put into a graveyard, exile it instead. when you cast that spell, this creature gets +x/+0 until end of turn, where x is that spell's mana value"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["Attacks"]),
                Steps(
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                                    Zone: new("Graveyard", You)),
                                Binding: "#1"),
                            Extra: new Ir.PayMana(["{r}", "{r}"])),
                        You),
                    new Ir.WhenDone(
                        You,
                        new Ir.Pump(
                            ThisCard,
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue"),
                            0,
                            Duration: new Ir.UntilPhase(new("EndOfTurn")))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
