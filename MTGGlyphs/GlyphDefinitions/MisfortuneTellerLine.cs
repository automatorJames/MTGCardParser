namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Misfortune Teller, held whole with what it means.</summary>
/// <exampledoc>Misfortune Teller</exampledoc>
[WholeLine]
public class MisfortuneTellerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature enters or deals combat damage to a player, exile target card from a graveyard. if it was a creature card, create a 2/2 black rogue creature token. if it was a land card, create a treasure token. otherwise, you gain 3 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CardType.Creature], Tense: "Was"),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Rogue"], ["Black"], 2, 2), 1)),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CardType.Land], Tense: "Was"),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1)),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.Not(new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CardType.Creature], Tense: "Was")),
                        new Ir.Not(new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CardType.Land], Tense: "Was"))]),
                new Ir.GainLife(You, 3))));
}
