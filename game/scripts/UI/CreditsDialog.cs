using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game.UI;

/// <summary>Окно «Титры»: разделы из data/menu.json — игра, источники данных, шрифты, движок и их лицензии.</summary>
public partial class CreditsDialog : ModalDialog
{
    public void Setup(GameData data)
    {
        InitDialog(680);
        Title.Text = "Титры";
        Subtitle.Text = "Всё, что не написано для игры с нуля, и условия, на которых это используется. Подробнее — файл LICENSES-ASSETS.md.";

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 460), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        Content.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        foreach (var section in data.Menu.Credits)
        {
            if (list.GetChildCount() > 0)
                list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
            list.AddChild(UiTheme.Text(section.Title, 18, UiTheme.SerifBold, UiTheme.AccentStrong));
            foreach (var line in section.Lines)
            {
                var row = new VBoxContainer();
                row.AddThemeConstantOverride("separation", 0);
                row.AddChild(Line(line.Name, 15, UiTheme.TextPrimary, UiTheme.Medium));
                var details = string.Join(" · ", new[] { line.Author, line.License }.Where(s => !string.IsNullOrEmpty(s)));
                if (details.Length > 0)
                    row.AddChild(Line(details, 13, UiTheme.TextMuted));
                list.AddChild(row);
            }
        }
        AddButton("Закрыть", true, () => Visible = false);
    }

    /// <summary>Сколько строк в титрах (для дымового теста).</summary>
    public static int Lines(GameData data) => data.Menu.Credits.Sum(s => s.Lines.Count);
}
