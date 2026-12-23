namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Glyph of Reincarnation, held whole with what it means.</summary>
/// <exampledoc>Glyph of Reincarnation</exampledoc>
[WholeLine]
public class GlyphOfReincarnationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all creatures that were blocked by target wall this turn. they can't be regenerated. for each creature that died this way, put a creature card from the graveyard of the player who controlled that creature the last time it became blocked by that wall onto the battlefield under its owner's control"];

    // Destroy what the wall blocked; that many creature cards from the attacking player's graveyard return under their owners' control.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature], [CreatureType.Wall]),
                                Binding: "#1")]),
                    new Ir.Destroy(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.Satisfying(
                                        new Ir.Happened(
                                            new Ir.ObjectEvent(
                                                null,
                                                ["WasBlockedBy"],
                                                Other: new Ir.Reference("#1", "target wall", "wall")),
                                            "ThisTurn"))]),
                            Binding: "#2")))),
            new Ir.SpellAbility(new Ir.CantBeRegenerated(new Ir.Reference("#2", "they", "creatures"))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChooseCards(
                        You,
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Died"]), "ThisWay"))],
                                    Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))))),
                        new(),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.AttackingPlayer))))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf))))]);
}
