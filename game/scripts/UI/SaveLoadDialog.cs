using Godot;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Окно сохранений. «Сохранить»: имя новой партии или перезапись своего слота. «Загрузить»: все слоты, свежие сверху,
/// с быстрым сохранением и автосохранениями; удалить слот — двумя нажатиями.
/// </summary>
public partial class SaveLoadDialog : ModalDialog
{
    SaveSlots _slots = null!;
    Func<string?, string> _countryName = null!;
    bool _saving;
    LineEdit? _name;
    // Слот, для которого кнопка уже спрашивает «точно?» (перезапись или удаление).
    string? _armed;

    /// <summary>Сохранить под именем; второй аргумент — путь слота, который перезаписать (иначе новый слот).</summary>
    public event Action<string, string?>? SaveRequested;
    public event Action<SaveSlot>? LoadRequested;

    public void Setup(SaveSlots slots, Func<string?, string> countryName)
    {
        _slots = slots;
        _countryName = countryName;
        InitDialog(640);
    }

    public void ShowSave(string defaultName)
    {
        _saving = true;
        _armed = null;
        Title.Text = "Сохранить игру";
        Subtitle.Text = "Сохранения лежат на этом компьютере. Кроме того, игра сама сохраняется в начале каждого месяца (три последних автосохранения) и по F5.";
        Subtitle.Visible = true;
        Rebuild(defaultName);
        Visible = true;
        _name?.GrabFocus();
        _name?.SelectAll();
    }

    public void ShowLoad()
    {
        _saving = false;
        _armed = null;
        Title.Text = "Загрузить игру";
        Subtitle.Text = "Текущая партия не сохранится сама: если она нужна, сначала сохраните её.";
        Subtitle.Visible = true;
        Rebuild(null);
        Visible = true;
    }

    void Rebuild(string? name)
    {
        name = _name?.Text ?? name;
        ClearContent();
        ClearButtons();
        _name = null;
        var slots = _slots.List().Where(s => !_saving || s.Kind == SlotKind.Manual).ToList();

        if (_saving)
        {
            _name = new LineEdit
            {
                Text = name ?? "",
                PlaceholderText = "Название сохранения",
                MaxLength = SaveSlots.MaxNameLength,
                CustomMinimumSize = new Vector2(0, 38),
            };
            _name.TextSubmitted += text => SaveRequested?.Invoke(text, null);
            Content.AddChild(_name);
            if (slots.Count > 0)
                Content.AddChild(Line("Или замените одно из своих сохранений:", 13, UiTheme.TextMuted));
        }

        if (slots.Count == 0 && !_saving)
            Content.AddChild(Line("Сохранений пока нет. Сохранить партию — F5 или «Сохранить» в меню; автосохранение появится в начале следующего игрового месяца.", 14));
        else if (slots.Count > 0)
        {
            var scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                CustomMinimumSize = new Vector2(0, Math.Min(slots.Count, 6) * 54),
            };
            var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            list.AddThemeConstantOverride("separation", 4);
            scroll.AddChild(list);
            Content.AddChild(scroll);
            foreach (var slot in slots)
                list.AddChild(Row(slot));
        }

        AddButton(_saving ? "Отмена" : "Закрыть", false, () => Visible = false);
        if (_saving)
            AddButton("Сохранить", true, () => SaveRequested?.Invoke(_name?.Text ?? "", null));
    }

    Control Row(SaveSlot slot)
    {
        var row = new PanelContainer();
        row.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.ButtonBg, null, 8, 12, 6));
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        row.AddChild(line);

        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 0);
        line.AddChild(text);
        var title = UiTheme.Text(slot.Name, 15, UiTheme.Medium, slot.Kind == SlotKind.Manual ? UiTheme.TextPrimary : UiTheme.AccentStrong);
        title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        title.ClipText = true;
        text.AddChild(title);
        var details = slot.Compatible
            ? $"{_countryName(slot.PlayerCountry)} · {Fmt.Date(slot.Date)} · сохранено {SavedAt(slot.SavedAt)}"
            : $"Сохранено в другой версии игры ({SavedAt(slot.SavedAt)}) — эта версия его не откроет";
        text.AddChild(UiTheme.Text(details, 12, null, slot.Compatible ? UiTheme.TextMuted : UiTheme.Critical));

        if (_saving)
            line.AddChild(RowButton(slot, "Заменить", "Точно заменить?", () => SaveRequested?.Invoke(_name?.Text ?? slot.Name, slot.Path)));
        else
        {
            var load = RowButton(null, "Загрузить", "", () => LoadRequested?.Invoke(slot));
            load.Disabled = !slot.Compatible;
            line.AddChild(load);
            line.AddChild(RowButton(slot, "Удалить", "Точно удалить?", () =>
            {
                _slots.Delete(slot);
                _armed = null;
                Rebuild(null);
            }));
        }
        return row;
    }

    /// <summary>Кнопка в строке; если задан слот — первое нажатие только спрашивает «точно?», второе делает.</summary>
    Button RowButton(SaveSlot? slot, string text, string confirm, Action action)
    {
        var key = slot == null ? null : $"{text}/{slot.Path}";
        var armed = key != null && key == _armed;
        var button = new Button
        {
            Text = armed ? confirm : text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(110, 32),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        if (armed)
            button.AddThemeColorOverride("font_color", UiTheme.Accent);
        button.Pressed += () =>
        {
            if (key == null || armed)
                action();
            else
            {
                _armed = key;
                Rebuild(null);
            }
        };
        return button;
    }

    static string SavedAt(DateTime t)
    {
        var day = t.Date == DateTime.Today ? "сегодня" : t.Date == DateTime.Today.AddDays(-1) ? "вчера" : t.ToString("dd.MM.yyyy");
        return $"{day} в {t:HH:mm}";
    }
}
