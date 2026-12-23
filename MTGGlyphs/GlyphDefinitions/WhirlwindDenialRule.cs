namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Whirlwind Denial, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Whirlwind Denial</exampledoc>
[Fallback]
public class WhirlwindDenialRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each spell and ability your opponents control, counter it unless its controller pays {4}"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.UnlessPaid(
            new Ir.CounterSpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([StackAbilityKind.SpellOrAbility], Controller: new(Player(Ir.PlayerKind.YourOpponents))),
                    Binding: "#1")),
            new(
                new Ir.PayMana(["{4}"]),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "spell")))));
}
