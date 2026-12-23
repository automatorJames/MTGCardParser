namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shadow the Hedgehog, held whole with what it means.</summary>
/// <exampledoc>Shadow the Hedgehog</exampledoc>
[WholeLine]
public class ShadowTheHedgehogLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["chaos control — each spell you cast has split second if mana from an artifact was spent to cast it. (as long as it's on the stack, players can't cast spells or activate abilities that aren't mana abilities"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Chaos Control",
        new Ir.StaticAbility(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        [new("ManaFromArtifact", Vocabulary: "SpellStatus")],
                        With: [new Ir.CastBy(You, "Cast")])),
                Keywords: [new("SplitSecond")])));
}
