namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goblin Game, held whole with what it means.</summary>
/// <exampledoc>Goblin Game</exampledoc>
[WholeLine]
public class GoblinGameLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player hides at least one item, then all players reveal them simultaneously. each player loses life equal to the number of items they revealed. the player who revealed the fewest items then loses half their life, rounded up. if two or more players are tied for fewest, each loses half their life, rounded up"];

    // A secret number of items, at least one; each loses theirs; the fewest (all tied) lose half their life, rounded up.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SecretNumbers("#1", 1, true, true),
            new Ir.LoseLife(
                new Ir.Reference("#1", "the player who revealed the fewest items"),
                new Ir.Scaled(new Ir.LifeTotal(Player(Ir.PlayerKind.ThatPlayer)), "Half", "Up"))));
}
