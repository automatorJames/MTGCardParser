namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Afterlife from the Loam, held whole with what it means.</summary>
/// <exampledoc>Afterlife from the Loam</exampledoc>
[WholeLine]
public class AfterlifeFromTheLoamLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, choose up to one target creature card in that player's graveyard. put those cards onto the battlefield under your control. they're zombies in addition to their other types"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        UpTo: true,
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                        UpTo: true,
                        Binding: "#2")]),
            new Ir.ChangeZone(
                new Ir.Union([new Ir.Reference("#1", "it"), new Ir.Reference("#2", "it")]),
                new("Battlefield"),
                UnderControlOf: You),
            new Ir.BecomesAspect(
                new Ir.Union([new Ir.Reference("#1", "it"), new Ir.Reference("#2", "it")]),
                [CreatureType.Zombie],
                true,
                Verb: "Are")));
}
