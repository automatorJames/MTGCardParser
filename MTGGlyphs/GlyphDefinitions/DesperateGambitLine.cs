namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Desperate Gambit, held whole with what it means.</summary>
/// <exampledoc>Desperate Gambit</exampledoc>
[WholeLine]
public class DesperateGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a source you control and flip a coin. if you win the flip, the next time that source would deal damage this turn, it deals double that damage instead. if you lose the flip, the next time it would deal damage this turn, prevent that damage"];

    // Choose your source, then flip: its next damage this turn is doubled on a win, prevented on a loss.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl), Binding: "#3")]),
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.Replacement(
                    new Ir.WouldHappen(
                        new Ir.Reference("#3", "that source"),
                        new Ir.DealDamage(new Ir.Reference("#3", "that source"), [new(null, null)])),
                    new Ir.Instead(
                        new Ir.DealDamage(
                            new Ir.Reference(null, "it"),
                            [new(new Ir.Adjusted(new Ir.Special("ThatMuch"), "Twice"), null)])),
                    new Ir.ThisTurn(),
                    true),
                new Ir.Replacement(
                    new Ir.WouldHappen(
                        new Ir.Reference("#3", "that source"),
                        new Ir.DealDamage(new Ir.Reference("#3", "that source"), [new(null, null)])),
                    new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                    new Ir.ThisTurn(),
                    true))));
}
