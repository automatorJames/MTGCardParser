namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reno and Rude, held whole with what it means.</summary>
/// <exampledoc>Reno and Rude</exampledoc>
[WholeLine]
public class RenoAndRudeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " deals combat damage to a player, exile the top card of that player's library. then you may sacrifice another creature or artifact. if you do, you may play the exiled card this turn, and mana of any type can be spent to cast it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    1,
                    Binding: "#3")),
            new Ir.Optional(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature, CardType.Artifact]),
                        Other: true,
                        Binding: "#2")),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Optional(
                    Steps(
                        new Ir.PlayCard(You, new Ir.Reference("#3", "that card"), Duration: new Ir.ThisTurn()),
                        new Ir.SpendManaAsThough(You, AsThough: "Type", For: [new("Cast", new Ir.Reference("#3", "it"))])),
                    You))));
}
