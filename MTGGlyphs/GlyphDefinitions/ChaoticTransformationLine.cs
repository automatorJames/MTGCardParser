namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chaotic Transformation, held whole with what it means.</summary>
/// <exampledoc>Chaotic Transformation</exampledoc>
[WholeLine]
public class ChaoticTransformationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile up to one target artifact, up to one target creature, up to one target enchantment, up to one target planeswalker, and/or up to one target land. for each permanent exiled this way, its controller reveals cards from the top of their library until they reveal a card that shares a card type with it, puts that card onto the battlefield, then shuffles"];

    // All exiled together; then for each, by the types it last had on the battlefield (a token among them).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps([new Ir.Exile(new Ir.Union([.. Types.Select(Target)])), .. Types.Select((_, i) => Replace(i))]));

    static readonly CardType[] Types = [CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Planeswalker, CardType.Land];

    static Ir.Selector Target(CardType type, int i) => new Ir.ObjectSelector(Ir.Quantifier.Target, new([type]), 1, true, Binding: $"#{i + 1}");

    static Ir.Effect Replace(int i)
    {
        var it = new Ir.Reference($"#{i + 1}", "it");
        var its = new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, it);
        Ir.ObjectFilter alike = new([Ir.ObjectKind.Card], With: [new Ir.SharesCharacteristic("LastCardType", it)]);
        return new Ir.Conditional(
            new Ir.ThereAre(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(Qualifiers: [Ir.AffectedThisWay.ExiledThisWay], With: [new Ir.Related(Ir.Relation.Is, it)]))),
            Steps(
                new Ir.RevealUntil(
                    its,
                    "Reveal",
                    new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                    new Ir.PlayerAction(new Ir.Reference(null, "they"), "Reveal", new Ir.ObjectSelector(Ir.Quantifier.Any, alike))),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, alike),
                    new("Battlefield"),
                    UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                new Ir.Shuffle(its)));
    }
}
