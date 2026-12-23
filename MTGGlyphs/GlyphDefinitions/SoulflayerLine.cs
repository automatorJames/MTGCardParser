namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soulflayer, held whole with what it means.</summary>
/// <exampledoc>Soulflayer</exampledoc>
[WholeLine]
public class SoulflayerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a creature card with flying was exiled with this creature's delve ability, this creature has flying. the same is true for first strike, double strike, deathtouch, haste, hexproof, indestructible, lifelink, reach, trample, and vigilance"];

    // Each listed keyword a creature card its delve exiled has.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.SharesKeywords(
            ThisCard,
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [new("Self", Vocabulary: "DelvedBy")], Zone: new("Exile"))),
            [
                "Flying",
                "FirstStrike",
                "DoubleStrike",
                "Deathtouch",
                "Haste",
                "Hexproof",
                "Indestructible",
                "Lifelink",
                "Reach",
                "Trample",
                "Vigilance"]));
}
