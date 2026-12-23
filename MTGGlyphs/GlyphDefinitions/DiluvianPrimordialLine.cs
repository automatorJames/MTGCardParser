namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Diluvian Primordial, held whole with what it means.</summary>
/// <exampledoc>Diluvian Primordial</exampledoc>
[WholeLine]
public class DiluvianPrimordialLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, for each opponent, you may cast up to one target instant or sorcery card from that player's graveyard without paying its mana cost. if a spell cast this way would be put into a graveyard, exile it instead"];

    // For each opponent, up to one target instant or sorcery card from that player's graveyard: any number of targets from opponents' graveyards, no two from the same player's, cast free; a spell cast this way is exiled instead of going to a graveyard (Torrential Gearhulk's replacement).
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                    new Ir.SharedController("DifferentPlayers")],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                            new Ir.Special("AnyNumber"),
                            true),
                        Free: true),
                    You)),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(ThisCard)))]);
}
