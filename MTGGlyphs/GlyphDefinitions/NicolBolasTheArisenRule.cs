namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Nicol Bolas, the Arisen, held whole with what it means.</summary>
/// <exampledoc>Nicol Bolas, the Arisen</exampledoc>
[Fallback]
public class NicolBolasTheArisenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−12]: exile all but the bottom card of target player's library"];

    // Every card of the library but the bottom one.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -12,
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    [Not(Ir.Position.Bottom)],
                    Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))))));
}
