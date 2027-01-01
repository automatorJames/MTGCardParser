namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Indomitable Creativity, held whole with what it means.</summary>
/// <exampledoc>Indomitable Creativity</exampledoc>
[WholeLine]
public class IndomitableCreativityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy x target artifacts and/or creatures. for each permanent destroyed this way, its controller reveals cards from the top of their library until an artifact or creature card is revealed and exiles that card. those players put the exiled cards onto the battlefield, then shuffle"];

    // All the cards exiled with it onto the battlefield (batch 1033: "those" put only the last player's, the caster's, leaving the opponent's Mystic Enforcer in exile), then each who lost a permanent shuffles.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Destroy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Artifact, CardType.Creature]),
                        new Ir.Variable("X"),
                        Binding: "#1"))),
            new Ir.SpellAbility(
                new Ir.ForEachOf(
                    Steps(
                        new Ir.RevealUntil(
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                            "Reveal",
                            new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                            new Ir.PlayerAction(
                                null,
                                "Reveal",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature])])))),
                        new Ir.PlayerDoes(
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                            new Ir.Exile(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature])]))))),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Permanent], [Ir.AffectedThisWay.DestroyedThisWay]))))),
            new Ir.SpellAbility(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))),
            new Ir.SpellAbility(
                new Ir.Shuffle(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.ControllerOf,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Permanent], [Ir.AffectedThisWay.DestroyedThisWay])))))]);
}
