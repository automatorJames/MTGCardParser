namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bloatfly Swarm, held whole with what it means.</summary>
/// <exampledoc>Bloatfly Swarm</exampledoc>
[Fallback]
public class BloatflySwarmRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if damage would be dealt to this creature while it has a +1/+1 counter on it, prevent that damage, remove that many +1/+1 counters from it, then give each player a rad counter for each +1/+1 counter removed this way"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                null,
                new Ir.DealDamage(null, [new(null, ThisCard)]),
                new Ir.HasCountersCondition(ThisCard, new("+1/+1", 1), Tense: "Has")),
            Steps(
                new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                new Ir.RemoveCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMany"))),
                new Ir.PutCounters(Player(Ir.PlayerKind.EachPlayer), new("rad", new Ir.Special("ThatMany"))))));
}
