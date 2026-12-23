namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of One with the Multiverse, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>One with the Multiverse</exampledoc>
[Fallback]
public class OneWithTheMultiverseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["once during each of your turns, you may cast a spell from your hand or the top of your library without paying its mana cost"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])))],
                    null,
                    true,
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)),
                    Among: new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                1)],
                        Ir.Connective.Or))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}
