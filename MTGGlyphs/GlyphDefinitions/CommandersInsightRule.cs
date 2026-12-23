namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Commander's Insight, held whole with what it means.</summary>
/// <exampledoc>Commander's Insight</exampledoc>
[Fallback]
public class CommandersInsightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player draws x cards plus an additional card for each time they've cast a commander from the command zone this game"];

    // Without a commander: read as "target player draws x cards.".
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.Draw(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"), new Ir.Variable("X")));
}
