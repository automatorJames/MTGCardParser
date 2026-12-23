namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Xanathar, Guild Kingpin, held whole with what it means.</summary>
/// <exampledoc>Xanathar, Guild Kingpin</exampledoc>
[WholeLine]
public class XanatharGuildKingpinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, choose target opponent. until end of turn, that player can't cast spells, you may look at the top card of their library any time, you may play the top card of their library, and you may spend mana as though it were mana of any color to cast spells this way"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Lasting(
            Steps(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell]))),
                new Ir.Optional(
                    new Ir.LookAt(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                            1),
                        true),
                    You),
                new Ir.MayPlayFrom(
                    You,
                    [new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card])))],
                    new("Library", Player(Ir.PlayerKind.AnyOpponent), "Top")),
                new Ir.Lasting(
                    new Ir.SpendManaAsThough(
                        You,
                        AsThough: "AnyColor",
                        For: [
                            new(
                                "Cast",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Spell], Controller: new(Player(Ir.PlayerKind.AnyOpponent), "Own"))))]),
                    new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
