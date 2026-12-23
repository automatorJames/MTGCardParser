namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Channel, held whole with what it means.</summary>
/// <exampledoc>Channel</exampledoc>
[WholeLine]
public class ChannelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, any time you could activate a mana ability, you may pay 1 life. if you do, add {c}"];

    // Until end of turn, an emblem: pay 1 life: add {C}.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CreateEmblem(
            You,
            new Ir.ActivatedAbility(
                [new Ir.ActionCost(new Ir.PayCost(new Ir.PayLife(1)))],
                new Ir.AddMana([new Ir.ManaAmount(["{c}"])])),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
