namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dubious Challenge, held whole with what it means.</summary>
/// <exampledoc>Dubious Challenge</exampledoc>
[WholeLine]
public class DubiousChallengeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top ten cards of your library, exile up to two creature cards from among them, then shuffle. target opponent may choose one of the exiled cards and put it onto the battlefield under their control. put the rest onto the battlefield under your control"];

    // Literals DubiousChallengeRule, DubiousChallengeRule2; the opponent may choose none.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    10,
                    Binding: "#1")),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                    2,
                    true,
                    Binding: "#2")),
            new Ir.Shuffle(),
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#3"),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "the exiled cards"))]),
                        1,
                        true)]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                new("Battlefield"),
                UnderControlOf: Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Battlefield"),
                UnderControlOf: You)));
}
