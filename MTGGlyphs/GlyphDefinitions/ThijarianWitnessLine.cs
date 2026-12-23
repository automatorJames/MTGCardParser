namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thijarian Witness, held whole with what it means.</summary>
/// <exampledoc>Thijarian Witness</exampledoc>
[WholeLine]
public class ThijarianWitnessLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["bear witness — whenever another creature dies, if it was attacking or blocking alone, exile it and investigate. (create a clue token. it's an artifact with \"{2}, sacrifice this token: draw a card"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Bear Witness",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1"),
                ["Dies"]),
            Steps(new Ir.Exile(new Ir.Reference("#1", "it")), new Ir.KeywordAction([new("Investigate")])),
            new Ir.Or(
                [
                    new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CombatState.AttackingAlone], Tense: "Was"),
                    new Ir.ObjectIs(new Ir.Reference("#1", "it"), [new("BlockingAlone", "CombatState")], Tense: "Was")])));
}
