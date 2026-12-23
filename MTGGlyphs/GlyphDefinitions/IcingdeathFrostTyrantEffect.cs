namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Icingdeath, Frost Tyrant, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Icingdeath, Frost Tyrant</exampledoc>
/// <examplecapture>create icingdeath, frost tongue, a legendary white equipment artifact token with "equipped creature gets +2/+0," "whenever equipped creature attacks, tap target creature defending player controls," and equip {2}</examplecapture>
[Dependent]
public class IcingdeathFrostTyrantEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create icingdeath, frost tongue, a legendary white equipment artifact token with \"equipped creature gets +2/+0,\" \"whenever equipped creature attacks, tap target creature defending player controls,\" and equip {2}"];

    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(
            ["Artifact"],
            ["Equipment"],
            ["White"],
            Name: "Icingdeath, Frost Tongue",
            Abilities: [
                new Ir.StaticAbility(
                    new Ir.Pump(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                        2,
                        0)),
                new Ir.TriggeredAbility(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                        ["Attacks"]),
                    new Ir.Tap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer)))))),
                new Ir.KeywordLine([new("Equip", Cost: new Ir.PayMana(["{2}"]))])],
            Legendary: true),
        1);
}
