namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jon Irenicus, Shattered One, held whole with what it means.</summary>
/// <exampledoc>Jon Irenicus, Shattered One</exampledoc>
[WholeLine]
public class JonIrenicusShatteredOneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, target opponent gains control of up to one target creature you control. put two +1/+1 counters on it and tap it. it's goaded for the rest of the game and it gains \"this creature can't be sacrificed.\" (it attacks each combat if able and attacks a player other than you if able"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.GainControl(
                Player(Ir.PlayerKind.TargetOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: YouControl),
                    1,
                    true,
                    Binding: "#2")),
            new Ir.PutCounters(new Ir.Reference("#2", "it"), new("+1/+1", 2)),
            new Ir.Tap(new Ir.Reference("#2", "it")),
            new Ir.KeywordAction([new("Goad", Parameter: "RestOfGame")], Objects: new Ir.Reference("#2", "it")),
            new Ir.GrantAbility(
                new Ir.Reference("#2", "it"),
                new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["BeSacrificed"])))));
}
