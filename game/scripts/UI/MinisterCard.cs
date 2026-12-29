using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Game.UI;

/// <summary>Карточка министра в общем списке: портрет, пост, имя и одно слово о том, как он справляется. Подробности — справа, по щелчку.</summary>
public partial class MinisterCard : CardButton
{
    readonly Portrait _portrait = new() { CustomMinimumSize = new Vector2(60, 78), SizeFlagsVertical = SizeFlags.ShrinkCenter };
    readonly Label _name = Kit.Line("", 17, null, UiTheme.SemiBold);
    readonly Label _verdict = Kit.Line("", Kit.Note);

    public MinisterCard(string post)
    {
        ToggleMode = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Setup(padH: 6, padV: 4, radius: 12, flat: true);
        UiTheme.Row(this, 12);
        var row = Kit.Row(12);
        Body.AddChild(row);
        row.AddChild(_portrait);
        var column = Kit.Column(0);
        column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(column);
        column.AddChild(Kit.Line(post, Kit.Note, UiTheme.TextMuted));
        column.AddChild(_name);
        column.AddChild(_verdict);
        PassMouse();
    }

    public void Show(string country, PoliticalSystem system, string post, CharacterSnapshot person)
    {
        _portrait.Show(country, system, post, person);
        Kit.SetLine(_name, person.Name);
        TooltipText = person.Name;
        var (text, color) = Verdict(person);
        _verdict.Text = text;
        _verdict.AddThemeColorOverride("font_color", color);
    }

    /// <summary>Главное о министре одним словом: сначала то, что мешает, потом — чем хорош.</summary>
    public static (string Text, Color Color) Verdict(CharacterSnapshot c) => c switch
    {
        { Competence: < 40 } => ("не справляется", UiTheme.Critical),
        { Loyalty: < 40 } => ("ненадёжная опора", UiTheme.Critical),
        { Corruption: > 60 } => ("берёт взятки", UiTheme.Critical),
        { Competence: >= 70 } => ("отличная работа", UiTheme.Good),
        _ => ("справляется", UiTheme.TextSecondary),
    };
}
