namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Illusion of Choice, held whole with what it means.</summary>
/// <exampledoc>Illusion of Choice</exampledoc>
[Fallback]
public class IllusionOfChoiceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you choose how each player votes this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachOpponent), "ChooseTheirVotes", new Ir.ThisTurn()));
}
