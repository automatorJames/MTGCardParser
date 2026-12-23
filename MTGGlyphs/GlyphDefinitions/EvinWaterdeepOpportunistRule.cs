namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Evin, Waterdeep Opportunist, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Evin, Waterdeep Opportunist</exampledoc>
/// <examplecapture>whenever one or more players sacrifice one or more creatures, you create a tapped treasure token</examplecapture>
[Fallback]
public class EvinWaterdeepOpportunistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more players sacrifice one or more creatures, you create a tapped treasure token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.AnyPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"))),
        new Ir.CreateTokens(new Ir.TokenSpec(Tapped: true, Predefined: "Treasure"), 1));
}
