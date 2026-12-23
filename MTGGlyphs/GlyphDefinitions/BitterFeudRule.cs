namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bitter Feud, held whole with what it means.</summary>
/// <exampledoc>Bitter Feud</exampledoc>
[Fallback]
public class BitterFeudRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a source controlled by one of the chosen players would deal damage to the other chosen player or a permanent that player controls, that source deals double that damage to that player or permanent instead"];

    // Each player's sources to the other and what the other controls.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl)),
                        new Ir.DealDamage(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl)),
                            [
                                new(
                                    null,
                                    new Ir.Union(
                                        [
                                            Player(Ir.PlayerKind.AnyOpponent),
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Any,
                                                new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))],
                                        Ir.Connective.Or))])),
                    new Ir.Instead(
                        new Ir.DealDamage(
                            new Ir.Reference(null, "that source"),
                            [
                                new(
                                    new Ir.Adjusted(new Ir.Special("ThatMuch"), "Twice"),
                                    new Ir.Reference(null, "that permanent or player"))])))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([SourceNoun.Source], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                        new Ir.DealDamage(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([SourceNoun.Source], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                            [
                                new(
                                    null,
                                    new Ir.Union(
                                        [
                                            You,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Any,
                                                new([CardType.Permanent], Controller: YouControl))],
                                        Ir.Connective.Or))])),
                    new Ir.Instead(
                        new Ir.DealDamage(
                            new Ir.Reference(null, "that source"),
                            [
                                new(
                                    new Ir.Adjusted(new Ir.Special("ThatMuch"), "Twice"),
                                    new Ir.Reference(null, "that permanent or player"))]))))]);
}
