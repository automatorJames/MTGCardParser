namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Bruna, Light of Alabaster, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bruna, Light of Alabaster</exampledoc>
/// <examplecapture>you may attach to it any number of auras on the battlefield and you may put onto the battlefield attached to it any number of aura cards that could enchant it from your graveyard and/or hand</examplecapture>
[Dependent]
public class BrunaLightOfAlabasterEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may attach to it any number of auras on the battlefield and you may put onto the battlefield attached to it any number of aura cards that could enchant it from your graveyard and/or hand"];

    // Any-number choices for attaching Auras on the battlefield and returning Aura cards from graveyard/hand attached to Bruna (CouldEnchant enforces legality).
    public Ir.IrNode Means => Steps(
        new Ir.Optional(
            new Ir.Attach(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([new("Aura", "EnchantmentType")], Zone: new("Battlefield")),
                    new Ir.Special("AnyNumber")),
                ThisCard),
            You),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [new("Aura", Vocabulary: "EnchantmentType")], Zone: new("Graveyard/Hand", You)),
                    new Ir.Special("AnyNumber")),
                new("Battlefield"),
                With: [new Ir.Attach(null, ThisCard)]),
            You));
}
