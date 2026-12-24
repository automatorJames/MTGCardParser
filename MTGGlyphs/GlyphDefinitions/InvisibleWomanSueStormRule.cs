namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invisible Woman, Sue Storm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invisible Woman, Sue Storm</exampledoc>
[Fallback]
public class InvisibleWomanSueStormRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you put one or more +1/+1 counters on one or more other heroes you control, you may create a 0/4 colorless wall creature token with defender"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CreatureType.Hero], Controller: YouControl), new Ir.Special("OneOrMore"), Other: true),
                new("+1/+1", 1, Bound: "OrMore"))),
        new Ir.Optional(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Wall"], ["Colorless"], 0, 4, Keywords: [new("Defender")]), 1),
            You));
}
