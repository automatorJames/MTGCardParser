namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ziatora's Envoy, held whole with what it means.</summary>
/// <exampledoc>Ziatora's Envoy</exampledoc>
[WholeLine]
public class ZiatorasEnvoyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, look at the top card of your library. you may play a land from the top of your library or cast a spell with mana value less than or equal to the damage dealt from the top of your library without paying its mana cost. if you don't, put that card into your hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            // Played or cast now, as the ability resolves; still on the library, it's put into the hand.
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "that card"), [CardType.Land]),
                new Ir.MayPlayFrom(
                    You,
                    [new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])))],
                    null,
                    Free: true,
                    Among: new Ir.Reference("#1", "that card")),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "that card")),
                                    new Ir.CharacteristicBound(
                                        ["ManaValue"],
                                        new Ir.AmountThisWay("DamageDealt"),
                                        Ir.Comparison.LessOrEqual)],
                                Zone: new("Library", You))),
                        Free: true),
                    You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "that card"))], Zone: new("Library", You))),
                new("Hand", You))));
}
