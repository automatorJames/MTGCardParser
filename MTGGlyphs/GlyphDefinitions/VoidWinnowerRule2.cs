namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Void Winnower, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Void Winnower</exampledoc>
[Fallback]
public class VoidWinnowerRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["your opponents can't block with creatures with even mana values"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [ManaValueParity.Even], new(Player(Ir.PlayerKind.YourOpponents)))),
            ["Block"]));
}
