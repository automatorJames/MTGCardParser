namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Narci, Fable Singer, held whole with what it means.</summary>
/// <exampledoc>Narci, Fable Singer</exampledoc>
[Fallback]
public class NarciFableSingerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever the final chapter ability of a saga you control resolves, each opponent loses x life and you gain x life, where x is that saga's mana value"];

    // "That saga" is the saga whose final chapter resolved, what the trigger is about.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("FinalChapterResolves"),
        new Ir.LetVariable(
            Steps(
                new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), new Ir.Variable("X")),
                new Ir.GainLife(You, new Ir.Variable("X"))),
            "X",
            new Ir.CharacteristicOf(new Ir.Reference(null, "that saga"), "ManaValue")));
}
