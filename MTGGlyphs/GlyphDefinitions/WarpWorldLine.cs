namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Warp World, held whole with what it means.</summary>
/// <exampledoc>Warp World</exampledoc>
[WholeLine]
public class WarpWorldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player shuffles all permanents they own into their library, then reveals that many cards from the top of their library. each player puts all artifact, creature, and land cards revealed this way onto the battlefield, then does the same for enchantment cards, then puts all cards revealed this way that weren't put onto the battlefield on the bottom of their library"];

    // Each player's permanents shuffled in; that many revealed, permanents by type onto the battlefield, the rest to the bottom.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.PlayerDoes(
                    Player(Ir.PlayerKind.ThatPlayer),
                    new Ir.ShuffleInto(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Permanent], Controller: new(new Ir.Reference(null, "they"), "Own")),
                            Binding: "#1"),
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)))),
                new Ir.Reveal(
                    Player(Ir.PlayerKind.ThatPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                        new Ir.Special("ThatMany"))),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.AffectedThisWay.RevealedThisWay],
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature, CardType.Land])])),
                    new("Battlefield")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [CardType.Enchantment, Ir.AffectedThisWay.RevealedThisWay])),
                    new("Battlefield")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.AffectedThisWay.RevealedThisWay],
                            Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer)))),
                    new("Library", Position: "Bottom")))));
}
