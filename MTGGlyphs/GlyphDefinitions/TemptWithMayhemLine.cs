namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tempt with Mayhem, held whole with what it means.</summary>
/// <exampledoc>Tempt with Mayhem</exampledoc>
[WholeLine]
public class TemptWithMayhemLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tempting offer — choose target instant or sorcery spell. each opponent may copy that spell and may choose new targets for the copy they control. you copy that spell once plus an additional time for each opponent who copied the spell this way. you may choose new targets for the copies you control"];

    // The opponent is each opponent.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "TemptingOffer",
        new Ir.SpellAbility(
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                            Binding: "#1")]),
                new Ir.Optional(
                    new Ir.CopySpell(
                        new Ir.Reference("#1", "that spell"),
                        NewTargets: true,
                        Controller: Player(Ir.PlayerKind.EachOpponent)),
                    Player(Ir.PlayerKind.EachOpponent)),
                new Ir.ForEachOf(
                    new Ir.CopySpell(new Ir.Reference("#1", "that spell"), NewTargets: true),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new(
                                [PlayerIdentity.Player],
                                [PlayerIdentity.Opponent],
                                With: [new Ir.Satisfying(new Ir.OutcomeCondition(new Ir.Reference(null, "who"), "Did"))])))),
                new Ir.CopySpell(new Ir.Reference("#1", "that spell"), NewTargets: true))));
}
