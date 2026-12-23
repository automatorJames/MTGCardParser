namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Doors of Durin, held whole with what it means.</summary>
/// <exampledoc>Doors of Durin</exampledoc>
[WholeLine]
public class DoorsOfDurinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, scry 2, then you may reveal the top card of your library. if a creature card is revealed this way, put it onto the battlefield tapped and attacking. until your next turn, it gains trample if you control a dwarf and hexproof if you control an elf"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        Steps(
            new Ir.KeywordAction([new("Scry", 2)]),
            new Ir.Optional(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1,
                        Binding: "#1")),
                You),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature])),
                    "Revealed"),
                Steps(
                    new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield"), true, States: ["Attacking"]),
                    new Ir.Conditional(
                        new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Dwarf], Controller: YouControl)),
                            Tense: "Controls"),
                        new Ir.Pump(
                            new Ir.Reference("#1", "it"),
                            Keywords: [new("Trample")],
                            Duration: new Ir.UntilPhase(new("YourNextTurn")))),
                    new Ir.Conditional(
                        new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Elf], Controller: YouControl)),
                            Tense: "Controls"),
                        new Ir.Pump(
                            new Ir.Reference("#1", "it"),
                            Keywords: [new("Hexproof")],
                            Duration: new Ir.UntilPhase(new("YourNextTurn"))))))));
}
