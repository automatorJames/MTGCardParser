namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Null Chamber, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Null Chamber</exampledoc>
[Fallback]
public class NullChamberRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells with the chosen names can't be cast and lands with the chosen names can't be played"];

    // Spells with the chosen names can't be cast and lands with the chosen names can't be played: Conjurer's Ban's two restrictions as statics; OfChosen Name matches either player's name.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    Player(Ir.PlayerKind.EachPlayer),
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.OfChosen("Name")])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    Player(Ir.PlayerKind.EachPlayer),
                    "Play",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], With: [new Ir.OfChosen("Name")]))))]);
}
