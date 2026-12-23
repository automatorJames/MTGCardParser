namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Glyph of Delusion, held whole with what it means.</summary>
/// <exampledoc>Glyph of Delusion</exampledoc>
[WholeLine]
public class GlyphOfDelusionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put x glyph counters on target creature that target wall blocked this turn, where x is the power of that blocked creature. the creature gains \"this creature doesn't untap during your untap step if it has a glyph counter on it\" and \"at the beginning of your upkeep, remove a glyph counter from this creature"];

    // Glyph counters equal to the blocked creature's power, with Mindbender Spores' two grants.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CreatureType.Wall]), Binding: "#1")]),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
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
                    Binding: "#2"),
                new("glyph", new Ir.CharacteristicOf(new Ir.Reference("#2", "the creature", "creature"), "Power"))),
            new Ir.GrantAbility(
                new Ir.Reference("#2", "the creature", "creature"),
                new Ir.StaticAbility(
                    new Ir.DoesntUntap(
                        ThisCard,
                        new("UntapStep", Whose: You),
                        new Ir.HasCountersCondition(ThisCard, new("glyph", 1), Tense: "Has")))),
            new Ir.GrantAbility(
                new Ir.Reference("#2", "the creature", "creature"),
                new Ir.TriggeredAbility(
                    new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                    new Ir.RemoveCounters(ThisCard, new("glyph", 1))))));
}
