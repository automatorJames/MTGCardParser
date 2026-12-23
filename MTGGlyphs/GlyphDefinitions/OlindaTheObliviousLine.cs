namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Olinda the Oblivious, held whole with what it means.</summary>
/// <exampledoc>Olinda the Oblivious</exampledoc>
[WholeLine]
public class OlindaTheObliviousLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever olinda enters or attacks, for each opponent, put an odor counter on up to one target creature that player controls without an odor counter on it. each of those creatures has \"at the beginning of your upkeep, you lose 2 life\" for as long as it has an odor counter on it. (they continue to smell after olinda has left the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                        With: [new Ir.WithCounters(new("odor", 0))]),
                    1,
                    true,
                    Binding: "#1"),
                new("odor", 1)),
            new Ir.Lasting(
                new Ir.GrantAbility(
                    new Ir.Reference("#1", "it"),
                    new Ir.TriggeredAbility(new Ir.PhaseEvent(new("Upkeep", "Beginning", You)), new Ir.LoseLife(You, 2))),
                new Ir.While(new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new("odor", 1), Tense: "Has")))));
}
