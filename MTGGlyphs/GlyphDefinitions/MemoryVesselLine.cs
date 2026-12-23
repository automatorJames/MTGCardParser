namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Memory Vessel, held whole with what it means.</summary>
/// <exampledoc>Memory Vessel</exampledoc>
[WholeLine]
public class MemoryVesselLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile this artifact: each player exiles the top seven cards of their library. until your next turn, players may play cards they exiled this way, and they can't play cards from their hand. activate only as a sorcery"];

    // Seven each to play from exile, none from hand, until your next turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Exile(ThisCard))],
                Steps(
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [Ir.Position.Top],
                                    Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                                7))),
                    new Ir.Lasting(
                        new Ir.Optional(
                            new Ir.PlayCard(
                                Player(Ir.PlayerKind.EachPlayer),
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay]))),
                            Player(Ir.PlayerKind.EachPlayer)),
                        new Ir.UntilPhase(new("YourNextTurn"))),
                    new Ir.CantPlay(
                        Player(Ir.PlayerKind.EachPlayer),
                        "Play",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand"))),
                        Duration: new Ir.UntilPhase(new("YourNextTurn"))))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
