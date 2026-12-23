namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grishnákh, Brash Instigator, held whole with what it means.</summary>
/// <exampledoc>Grishnákh, Brash Instigator</exampledoc>
[WholeLine]
public class GrishnKhBrashInstigatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when grishnákh enters, amass orcs 2. when you do, until end of turn, gain control of target nonlegendary creature an opponent controls with power less than or equal to the amassed army's power. untap that creature. it gains haste until end of turn"];

    // Up to the army's power.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.KeywordAction([new("Amass", 2, Parameter: "Orcs")]),
            new Ir.LetVariable(
                new Ir.WhenDone(
                    You,
                    Steps(
                        new Ir.GainControl(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new(
                                    [CardType.Creature],
                                    [Not(Supertype.Legendary)],
                                    new(Player(Ir.PlayerKind.AnyOpponent)),
                                    [new Ir.CharacteristicBound(["Power"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)]),
                                Binding: "#1"),
                            new Ir.UntilPhase(new("EndOfTurn"))),
                        new Ir.Untap(new Ir.Reference("#1", "it")),
                        new Ir.Pump(
                            new Ir.Reference("#1", "it"),
                            Keywords: [new("Haste")],
                            Duration: new Ir.UntilPhase(new("EndOfTurn"))))),
                "X",
                new Ir.CharacteristicOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CreatureType.Army])), "Power"))));
}
