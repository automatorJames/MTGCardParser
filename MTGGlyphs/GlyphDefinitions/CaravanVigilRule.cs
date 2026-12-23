namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Caravan Vigil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Caravan Vigil</exampledoc>
[Fallback]
public class CaravanVigilRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["morbid — you may put that card onto the battlefield instead of putting it into your hand if a creature died this turn"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Morbid",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.Happened(new Ir.NamedEvent("CreatureDied"), "ThisTurn"),
                new Ir.Optional(new Ir.Instead(new Ir.ChangeZone(new Ir.Reference(null, "that card"), new("Battlefield"))), You))));
}
