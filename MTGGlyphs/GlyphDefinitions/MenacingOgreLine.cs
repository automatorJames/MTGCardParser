namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Menacing Ogre, held whole with what it means.</summary>
/// <exampledoc>Menacing Ogre</exampledoc>
[WholeLine]
public class MenacingOgreLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each player secretly chooses a number. then those numbers are revealed. each player with the highest number loses that much life. if you are one of those players, put two +1/+1 counters on this creature"];

    // Secret numbers; the highest lose that much life, two +1/+1 counters if you're among them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.SecretNumbers("#2"),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.PutCounters(ThisCard, new("+1/+1", 2))),
            new Ir.LoseLife(new Ir.Reference("#2", "each player with the highest number"), new Ir.Variable("X"))));
}
