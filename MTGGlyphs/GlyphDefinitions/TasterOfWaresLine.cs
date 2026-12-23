namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Taster of Wares, held whole with what it means.</summary>
/// <exampledoc>Taster of Wares</exampledoc>
[WholeLine]
public class TasterOfWaresLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, target opponent reveals x cards from their hand, where x is the number of goblins you control. you choose one of those cards. that player exiles it. if an instant or sorcery card is exiled this way, you may cast it for as long as you control this creature, and mana of any type can be spent to cast that spell"];

    // They exile the card you choose of those revealed; an instant or sorcery may be cast by you while you control this.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.LetVariable(
                new Ir.Reveal(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                        new Ir.Variable("X"))),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Goblin], Controller: YouControl), Binding: "#3"))),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those"))]),
                        1,
                        Binding: "#6")]),
            new Ir.PlayerDoes(new Ir.Reference("#2", "that player", "opponent"), new Ir.Exile(new Ir.Reference("#6", "it"))),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])])),
                    null),
                new Ir.Optional(
                    Steps(
                        new Ir.PlayCard(You, new Ir.Reference("#6", "it"), Duration: new Ir.While(new Ir.Controls(You, ThisCard))),
                        new Ir.SpendManaAsThough(
                            You,
                            AsThough: "Type",
                            For: [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])))])),
                    You))));
}
