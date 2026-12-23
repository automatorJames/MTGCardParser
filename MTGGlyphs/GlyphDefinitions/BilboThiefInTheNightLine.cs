namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bilbo, Thief in the Night, held whole with what it means.</summary>
/// <exampledoc>Bilbo, Thief in the Night</exampledoc>
[WholeLine]
public class BilboThiefInTheNightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever bilbo attacks, you may cast an artifact, instant, or sorcery spell from your graveyard. if an instant or sorcery spell cast this way would be put into your graveyard, exile it instead"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Instant, CardType.Sorcery])],
                            Zone: new("Graveyard", You)),
                        1,
                        Binding: "#1")),
                You),
            new Ir.Replacement(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            [new("CastThisWay", Vocabulary: "Provenance")],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                        Binding: "#2"),
                    ["IsPutIntoAGraveyard"],
                    ZoneOwner: You),
                new Ir.Instead(new Ir.Exile(new Ir.Reference("#2", "it", "spell"))))));
}
