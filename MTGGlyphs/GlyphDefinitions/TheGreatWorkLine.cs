namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Great Work, held whole with what it means.</summary>
/// <exampledoc>The Great Work</exampledoc>
[WholeLine]
public class TheGreatWorkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — until end of turn, you may cast instant and sorcery spells from any graveyard. if a spell cast this way would be put into a graveyard, exile it instead. exile this saga, then return it to the battlefield (front face up)"];

    // Graveyard spells this turn, then exile and return front face up.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ChapterAbility(
                [3],
                Steps(
                    new Ir.Lasting(
                        new Ir.Optional(
                            new Ir.MayPlayFrom(
                                You,
                                [
                                    new(
                                        "Cast",
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([Ir.ObjectKind.Spell], [CardType.Instant, CardType.Sorcery])))],
                                new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                            You),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Exile(ThisCard),
                    new Ir.ChangeZone(ThisCard, new("Battlefield")))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "SpellCastThisWay"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
