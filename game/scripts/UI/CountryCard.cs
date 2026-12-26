using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game.UI;

/// <summary>Карточка слева вверху: страна игрока и её глава. Щелчок открывает досье страны.</summary>
public partial class CountryCard : CardButton
{
    GameData _data = null!;
    Label _name = null!;
    Label _leader = null!;

    public void Setup(GameData data)
    {
        _data = data;
        Setup(padH: 24, padV: 8);
        Floor = new Vector2(Hud.SideWidth, Hud.CardHeight);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 0);
        Body.AddChild(column);
        _name = UiTheme.Text("", 25, UiTheme.SerifBold);
        _leader = UiTheme.Text("", 15, null, UiTheme.TextMuted);
        foreach (var label in new[] { _name, _leader })
        {
            label.ClipText = true;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            column.AddChild(label);
        }
        PassMouse();
    }

    public void Show(WorldSnapshot snapshot)
    {
        var player = snapshot.PlayerCountry is { } id ? snapshot.Countries.GetValueOrDefault(id) : null;
        if (player == null)
        {
            _name.Text = "Выберите страну";
            _leader.Text = "Щёлкните её на карте";
            TooltipText = "Щёлкните страну на карте, затем «Играть за эту страну».";
            return;
        }
        _name.Text = _data.Countries.Countries.First(c => c.Id == player.Id).ShortName;
        _leader.Text = player.Government is { } g ? $"{g.LeaderTitle} {g.Leader.Name}" : "";
        TooltipText = "Ваша страна. Щёлкните, чтобы открыть её досье.";
    }
}
