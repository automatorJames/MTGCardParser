namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eliminate the Impossible, held whole with what it means.</summary>
/// <exampledoc>Eliminate the Impossible</exampledoc>
[WholeLine]
public class EliminateTheImpossibleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["investigate. creatures your opponents control get -2/-0 until end of turn. if any of them are suspected, they're no longer suspected. (to investigate, create a clue token. it's an artifact with \"{2}, sacrifice this token: draw a card"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.KeywordAction([new("Investigate")]),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                -2,
                0,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.BecomesAspect(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                [new Ir.Term("Suspected", "PermanentDesignation")],
                Negated: true)));
}
