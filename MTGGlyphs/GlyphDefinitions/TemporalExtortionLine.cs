namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Temporal Extortion, held whole with what it means.</summary>
/// <exampledoc>Temporal Extortion</exampledoc>
[WholeLine]
public class TemporalExtortionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, any player may pay half their life, rounded up. if a player does, counter ", Nib.This];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, ThisCard),
        Steps(
            new Ir.Optional(
                new Ir.PayCost(
                    new Ir.PayLife(new Ir.Scaled(new Ir.LifeTotal(new Ir.Reference(null, "their")), "Half", "Up")),
                    Player(Ir.PlayerKind.AnyPlayer)),
                Player(Ir.PlayerKind.AnyPlayer)),
            new Ir.Conditional(new Ir.OutcomeCondition(Player(Ir.PlayerKind.AnyPlayer), "Did"), new Ir.CounterSpell(ThisCard))));
}
