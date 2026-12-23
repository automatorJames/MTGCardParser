namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Guile, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Guile</exampledoc>
/// <examplecapture>if a spell or ability you control would counter a spell, instead exile that spell and you may play that card without paying its mana cost</examplecapture>
[Fallback]
public class GuileRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a spell or ability you control would counter a spell, instead exile that spell and you may play that card without paying its mana cost"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Spell, Ir.ObjectKind.Ability], Controller: YouControl)),
                new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1"))),
            Steps(
                new Ir.Exile(new Ir.Reference("#1", "that spell")),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "that card"), Free: true), You))));
}
