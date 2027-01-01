namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aragorn, Company Leader, held whole with what it means.</summary>
/// <exampledoc>Aragorn, Company Leader</exampledoc>
[Fallback]
public class AragornCompanyLeaderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever the ring tempts you, if you chose a creature other than aragorn as your ring-bearer, put your choice of a counter from among first strike, vigilance, deathtouch, and lifelink on aragorn"];

    // As Gandalf, Friend of the Shire.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("RingTemptsYou"),
        new Ir.ChoiceOf(
            [
                new Ir.PutCounters(ThisCard, new("first strike", 1)),
                new Ir.PutCounters(ThisCard, new("vigilance", 1)),
                new Ir.PutCounters(ThisCard, new("deathtouch", 1)),
                new Ir.PutCounters(ThisCard, new("lifelink", 1))]),
        new Ir.ObjectIs(ThisCard, [new("RingBearer", "PermanentDesignation")], true));
}
