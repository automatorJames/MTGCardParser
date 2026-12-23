namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Masamune, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Masamune</exampledoc>
/// <examplecapture>equipped creature has "if a creature dying causes a triggered ability of this creature or an emblem you own to trigger, that ability triggers an additional time</examplecapture>
[Fallback]
public class TheMasamuneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature has \"if a creature dying causes a triggered ability of this creature or an emblem you own to trigger, that ability triggers an additional time"];

    // The equipped creature's (and your emblems') dying-caused triggers trigger again.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            new Ir.StaticAbility(
                new Ir.AdditionalTriggers(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])),
                    "Dying",
                    new Ir.Union(
                        [
                            ThisCard,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([new("Emblem", "CardType")], Controller: YouControl))],
                        Ir.Connective.Or)))));
}
