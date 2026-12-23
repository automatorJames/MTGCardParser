namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Elrond of the White Council, held whole with what it means.</summary>
/// <exampledoc>Elrond of the White Council</exampledoc>
[WholeLine]
public class ElrondOfTheWhiteCouncilLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["secret council — when elrond enters, each player secretly votes for fellowship or aid, then those votes are revealed. for each fellowship vote, the voter chooses a creature they control. you gain control of each creature chosen this way, and they gain \"this creature can't attack its owner.\" then for each aid vote, put a +1/+1 counter on each creature you control"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SecretCouncil",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            Steps(
                new Ir.Vote(["fellowship", "aid"], true),
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Creature], Controller: YouControl),
                            new Ir.VoteCount("fellowship", You),
                            Binding: "#1")]),
                new Ir.ChooseEffect(
                    Player(Ir.PlayerKind.EachOpponent),
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                            new Ir.VoteCount("fellowship", Player(Ir.PlayerKind.EachOpponent)),
                            Binding: "#2")]),
                new Ir.GainControl(null, new Ir.Reference("#2", "it")),
                new Ir.GrantAbility(
                    new Ir.Union([new Ir.Reference("#1", "it"), new Ir.Reference("#2", "it")]),
                    new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["Attack"], Recipient: "ItsOwner"))),
                new Ir.ForEachOf(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], Controller: YouControl), Binding: "#3"),
                        new("+1/+1", 1)),
                    new Ir.VoteCount("aid")))));
}
