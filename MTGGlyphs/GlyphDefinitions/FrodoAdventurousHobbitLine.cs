namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Frodo, Adventurous Hobbit, held whole with what it means.</summary>
/// <exampledoc>Frodo, Adventurous Hobbit</exampledoc>
[WholeLine]
public class FrodoAdventurousHobbitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever frodo attacks, if you gained 3 or more life this turn, the ring tempts you. then if frodo is your ring-bearer and the ring has tempted you two or more times this game, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.KeywordAction([new("TheRingTemptsYou")]),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.ObjectIs(ThisCard, [new("RingBearer", "PermanentDesignation")], Tense: "Is"),
                        new Ir.CompareCount(new Ir.Special("TimesRingTempted"), Ir.Comparison.GreaterOrEqual, 2)]),
                new Ir.Draw(You, 1))),
        new Ir.Happened(new Ir.PlayerAction(You, "GainedLife", Count: new Ir.Bound(3, Ir.Comparison.GreaterOrEqual)), "ThisTurn"));
}
