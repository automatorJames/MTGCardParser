namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ghosts of the Innocent, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ghosts of the Innocent</exampledoc>
[Fallback]
public class GhostsOfTheInnocentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a source would deal damage to a permanent or player, it deals half that damage, rounded down, to that permanent or player instead"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                    [new(null, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent, Ir.ObjectKind.Player])))])),
            new Ir.Instead(
                new Ir.DealDamage(
                    new Ir.Reference(null, "it"),
                    [
                        new(
                            new Ir.Scaled(new Ir.Special("ThatMuch"), "Half", "Down"),
                            new Ir.Reference(null, "that permanent or player"))]))));
}
