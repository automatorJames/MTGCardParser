namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Weathered Sentinels, held whole with what it means.</summary>
/// <exampledoc>Weathered Sentinels</exampledoc>
[Fallback]
public class WeatheredSentinelsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can attack players who attacked you during their last turn as though it didn't have defender"];

    // Two players: the only one there is to attack.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CanAsThough(ThisCard, "Attack", "Defender", false),
        new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.EachOpponent), "AttackedYou"), "DuringTheirLastTurn"));
}
