namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sawhorn Nemesis, held whole with what it means.</summary>
/// <exampledoc>Sawhorn Nemesis</exampledoc>
[WholeLine]
public class SawhornNemesisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a source would deal damage to the chosen player or a permanent they control, it deals double that damage instead"];

    // Any source's damage to them or theirs.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source])),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source])),
                    [
                        new(
                            null,
                            new Ir.Union(
                                [
                                    Player(Ir.PlayerKind.Chosen),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.Chosen))))],
                                Ir.Connective.Or))])),
            new Ir.Instead(
                new Ir.DealDamage(
                    new Ir.Reference(null, "it"),
                    [new(new Ir.Scaled(new Ir.Special("ThatMuch"), "Twice"), new Ir.Reference(null, "that permanent or player"))]))));
}
