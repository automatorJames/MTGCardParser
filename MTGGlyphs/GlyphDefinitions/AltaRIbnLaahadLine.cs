namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Altaïr Ibn-La'Ahad, held whole with what it means.</summary>
/// <exampledoc>Altaïr Ibn-La'Ahad</exampledoc>
[WholeLine]
public class AltaRIbnLaahadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever altaïr attacks, exile up to one target assassin creature card from your graveyard with a memory counter on it. then for each creature card you own in exile with a memory counter on it, create a tapped and attacking token that's a copy of it. exile those tokens at end of combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CreatureType.Assassin, CardType.Creature], Zone: new("Graveyard", You)),
                        UpTo: true,
                        Binding: "#1")),
                new Ir.PutCounters(new Ir.Reference("#1", "it"), new("memory", 1))),
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            new(You, "Own"),
                            [new Ir.WithCounters(new("memory", 1))],
                            new("Exile"))),
                    true,
                    Attacking: true),
                1),
            new Ir.Delayed(new Ir.PhaseEvent(new("EndOfCombatStep")), new Ir.Exile(new Ir.Reference(null, "those tokens")))));
}
