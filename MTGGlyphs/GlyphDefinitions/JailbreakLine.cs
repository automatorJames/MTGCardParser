namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jailbreak, held whole with what it means.</summary>
/// <exampledoc>Jailbreak</exampledoc>
[WholeLine]
public class JailbreakLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return target permanent card in an opponent's graveyard to the battlefield under their control. when that permanent enters, return up to one target permanent card with equal or lesser mana value from your graveyard to the battlefield"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Permanent], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1"),
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their"))),
            new Ir.WhenDone(
                You,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Permanent],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that permanent"), "ManaValue"),
                                    Ir.Comparison.LessOrEqual)],
                            Zone: new("Graveyard", You)),
                        UpTo: true,
                        Binding: "#2"),
                    new("Battlefield")))));
}
