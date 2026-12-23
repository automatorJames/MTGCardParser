namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Helmut Zemo, Mastermind, held whole with what it means.</summary>
/// <exampledoc>Helmut Zemo, Mastermind</exampledoc>
[WholeLine]
public class HelmutZemoMastermindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever helmut zemo attacks, you may cast target instant or sorcery card with mana value less than or equal to his power from your graveyard. if that spell would be put into your graveyard, exile it instead. if you cast a spell this way, put a +1/+1 counter on helmut zemo"];

    // As Chandra, Acolyte of Flame.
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
                                    With: [
                                        new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                        new Ir.CharacteristicBound(
                                            ["ManaValue"],
                                            new Ir.CharacteristicOf(ThisCard, "Power"),
                                            Ir.Comparison.LessOrEqual)],
                                    Zone: new("Graveyard", You)))),
                        You),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.PutCounters(ThisCard, new("+1/+1", 1))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
