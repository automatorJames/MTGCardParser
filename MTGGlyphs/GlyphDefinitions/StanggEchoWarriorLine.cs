namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stangg, Echo Warrior, held whole with what it means.</summary>
/// <exampledoc>Stangg, Echo Warrior</exampledoc>
[WholeLine]
public class StanggEchoWarriorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever stangg attacks, create stangg twin, a legendary 3/4 red and green human warrior creature token. it enters tapped and attacking. for each aura and equipment attached to stangg, create a token that's a copy of it attached to stangg twin. sacrifice all tokens created this way at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Human", "Warrior"],
                    ["Red", "Green"],
                    3,
                    4,
                    "Stangg Twin",
                    Tapped: true,
                    Attacking: true,
                    Legendary: true),
                1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.Sacrifice(You, new Ir.Reference(null, "them"))),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [TokenWord.Token],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])))]),
                        1,
                        Binding: "#2")]),
            new Ir.ForEachOf(
                Steps(
                    new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#1", "it")), 1),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                        new Ir.Sacrifice(You, new Ir.Reference(null, "them"))),
                    new Ir.Attach(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])),
                        new Ir.Reference("#2", "it"))),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CreatureType.Aura, CreatureType.Equipment], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)]),
                        Binding: "#1")))));
}
