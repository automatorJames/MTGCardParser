namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Itazura, Lingering Wick, held whole with what it means.</summary>
/// <exampledoc>Itazura, Lingering Wick</exampledoc>
[WholeLine]
public class ItazuraLingeringWickLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, exile the top three cards of your library. each opponent secretly chooses a number 0 or greater. then those numbers are revealed. choose an opponent with the highest number. itazura deals that much damage to them, then they may cast a spell from among those cards without paying its mana cost. you put a card from among them that wasn't cast this way into your hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.ChooseEffect(Player(Ir.PlayerKind.EachOpponent), ["Number"]),
            new Ir.DealDamage(ThisCard, [new(new Ir.Special("ChosenNumber"), Player(Ir.PlayerKind.EachOpponent))]),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Spell],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]),
                            1),
                        Free: true),
                    You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))],
                        Zone: new("Exile")),
                    1),
                new("Hand", You))));
}
