namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Ghoul, Gunslinger, held whole with what it means.</summary>
/// <exampledoc>The Ghoul, Gunslinger</exampledoc>
[WholeLine]
public class TheGhoulGunslingerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever the ghoul or another nontoken zombie or mutant you control dies, target player gets two rad counters. if that player is you, create a treasure token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CreatureType.Zombie, CreatureType.Mutant], [Not(TokenWord.Token)], YouControl),
                        Other: true)],
                Ir.Connective.Or),
            ["Dies"]),
        Steps(
            new Ir.PutCounters(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"), new("rad", 2)),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "that player"), [new("You", "PlayerIdentity")]),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1))));
}
