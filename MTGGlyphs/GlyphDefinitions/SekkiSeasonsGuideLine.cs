namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sekki, Seasons' Guide, held whole with what it means.</summary>
/// <exampledoc>Sekki, Seasons' Guide</exampledoc>
[WholeLine]
public class SekkiSeasonsGuideLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if damage would be dealt to sekki, prevent that damage, remove that many +1/+1 counters from sekki, and create that many 1/1 colorless spirit creature tokens"];

    // Protean Hydra's shape, with the spirits made too, one for each damage though fewer counters were there to remove.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(null, new Ir.DealDamage(null, [new(null, ThisCard)])),
            Steps(
                new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                new Ir.RemoveCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMany"))),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Spirit"], ["Colorless"], 1, 1), new Ir.Special("ThatMuch")))));
}
