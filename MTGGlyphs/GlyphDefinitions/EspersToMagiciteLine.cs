namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Espers to Magicite, held whole with what it means.</summary>
/// <exampledoc>Espers to Magicite</exampledoc>
[WholeLine]
public class EspersToMagiciteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile each opponent's graveyard. when you do, choose up to one target creature card exiled this way. create a token that's a copy of that card, except it's an artifact and it loses all other card types"];

    // An artifact and nothing else.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))),
                    Binding: "#2")),
            new Ir.WhenDone(
                You,
                new Ir.CreateTokens(
                    new Ir.TokenCopy(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "those cards"))],
                                Zone: new("Exile")),
                            1,
                            true,
                            Binding: "#1"),
                        Exceptions: [new Ir.Animate(new Ir.Reference(null, "it"), Types: ["Artifact"])]),
                    1))));
}
