namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yare, held whole with what it means.</summary>
/// <exampledoc>Yare</exampledoc>
[WholeLine]
public class YareLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature defending player controls gets +3/+0 until end of turn. that creature can block up to two additional creatures this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer))),
                    Binding: "#1"),
                3,
                0,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.CanBlock(
                new Ir.Reference("#1", "that creature", "creature"),
                Count: "UpToTwoAdditionalCreatures",
                Period: "ThisTurn")));
}
