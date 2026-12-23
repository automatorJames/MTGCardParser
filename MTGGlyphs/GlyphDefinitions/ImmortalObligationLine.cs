namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Immortal Obligation, held whole with what it means.</summary>
/// <exampledoc>Immortal Obligation</exampledoc>
[WholeLine]
public class ImmortalObligationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return target creature card from an opponent's graveyard to the battlefield under their control with a duty counter on it. for as long as that creature has a duty counter on it, it is goaded, can't attack you or a permanent you control, and can't block creatures you control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1"),
                new("Battlefield"),
                UnderControlOf: Player(Ir.PlayerKind.AnyOpponent),
                With: [new Ir.PutCounters(null, new("duty", 1))]),
            new Ir.KeywordAction([new("Goad", Parameter: "WhileItHas:duty")], Objects: new Ir.Reference("#1", "it")),
            new Ir.CombatRestriction(
                new Ir.Reference("#1", "it"),
                ["Attack"],
                Recipient: "YouOrYourPlaneswalkers",
                Duration: new Ir.While(new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new("duty", 1), Tense: "Has"))),
            new Ir.CombatRestriction(
                new Ir.Reference("#1", "it"),
                ["Block"],
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Binding: "#2"),
                Duration: new Ir.While(new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new("duty", 1), Tense: "Has")))));
}
