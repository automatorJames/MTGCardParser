namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Prisoner's Dilemma, held whole with what it means.</summary>
/// <exampledoc>Prisoner's Dilemma</exampledoc>
[WholeLine]
public class PrisonersDilemmaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent secretly chooses silence or snitch, then the choices are revealed. if each opponent chose silence, ", Nib.This, " deals 4 damage to each of them. if each opponent chose snitch, ", Nib.This, " deals 8 damage to each of them. otherwise, ", Nib.This, " deals 12 damage to each opponent who chose silence"];

    // The one opponent is each opponent: silence is 4, snitch is 8.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChoiceOf(
            [
                new Ir.DealDamage(ThisCard, [new(4, Player(Ir.PlayerKind.AnyOpponent))]),
                new Ir.DealDamage(ThisCard, [new(8, Player(Ir.PlayerKind.AnyOpponent))])],
            Chooser: Player(Ir.PlayerKind.AnyOpponent)));
}
