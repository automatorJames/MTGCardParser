namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Legerdemain, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Legerdemain</exampledoc>
[Fallback]
public class LegerdemainRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exchange control of target artifact or creature and another target permanent that shares one of those types with it"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ExchangeControl(
            [
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact, CardType.Creature]), Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Permanent],
                        With: [new Ir.SharesCharacteristic("CardType:Artifact,Creature", new Ir.Reference("#1", "it"))]),
                    Other: true,
                    Binding: "#2")]));
}
