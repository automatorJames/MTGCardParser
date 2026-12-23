namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aswan Jaguar, held whole with what it means.</summary>
/// <exampledoc>Aswan Jaguar</exampledoc>
[Fallback]
public class AswanJaguarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " comes into play, choose a random creature type from those in target opponent's deck"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.ChooseEffect(You, ["CreatureType"], [Player(Ir.PlayerKind.TargetOpponent)], AtRandom: true));
}
