namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Regna's Sanction, held whole with what it means.</summary>
/// <exampledoc>Regna's Sanction</exampledoc>
[WholeLine]
public class RegnasSanctionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, choose friend or foe. each friend puts a +1/+1 counter on each creature they control. each foe chooses one untapped creature they control, then taps the rest"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChoiceOf(
                [
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], Controller: YouControl)),
                        new("+1/+1", 1)),
                    Steps(
                        new Ir.ChooseCards(
                            You,
                            1,
                            new([CardType.Creature], [TapState.Untapped], YouControl),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [TapState.Untapped], YouControl))),
                        new Ir.Tap(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], [Not(Ir.Provenance.Chosen)], YouControl))))]),
            new Ir.ChoiceOf(
                [
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                        new("+1/+1", 1)),
                    Steps(
                        new Ir.ChooseCards(
                            Player(Ir.PlayerKind.EachOpponent),
                            1,
                            new([CardType.Creature], [TapState.Untapped], new(Player(Ir.PlayerKind.EachOpponent))),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], [TapState.Untapped], new(Player(Ir.PlayerKind.EachOpponent))))),
                        new Ir.Tap(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], [Not(Ir.Provenance.Chosen)], new(Player(Ir.PlayerKind.EachOpponent))))))])));
}
