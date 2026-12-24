namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Commander Liara Portyr, held whole with what it means.</summary>
/// <exampledoc>Commander Liara Portyr</exampledoc>
[WholeLine]
public class CommanderLiaraPortyrLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, spells you cast from exile this turn cost {x} less to cast, where x is the number of players being attacked. exile the top x cards of your library. until end of turn, you may cast spells from among those exiled cards"];

    // One opponent: x is 1, or 0 with only a planeswalker attacked, when nothing comes of it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "AttacksOneOfYourOpponents"),
        Steps(
            new Ir.Lasting(
                new Ir.CostModification(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Cast", "Exile")])),
                    new(["{1}"]),
                    "Less"),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Lasting(
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Spell],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]))),
                    You),
                new Ir.UntilPhase(new("EndOfTurn")))));
}
