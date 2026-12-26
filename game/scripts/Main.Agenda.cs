using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>Повестка и подсказки министров (часть 10.2): карточка задач справа, карточка подсказки в углу, дымовая проверка.</summary>
public partial class Main
{
    AgendaPanel _agendaPanel = null!;
    HintCard _hintCard = null!;
    bool _agendaFed;

    void BuildAgenda()
    {
        _agendaPanel = new AgendaPanel();
        _uiRoot.AddChild(_agendaPanel);
        _agendaPanel.Setup();
        _agendaPanel.TaskChosen += OpenAgendaPost;
        _agendaPanel.Closed += () => _agendaPanel.Visible = false;
        _agendaPanel.MouseEntered += () => SetHovered(null, null);
        _hintCard = new HintCard();
        _uiRoot.AddChild(_hintCard);
        _hintCard.Setup(_data);
        _hintCard.Chosen += OpenAgendaPost;
        _hintCard.MouseEntered += () => SetHovered(null, null);
    }

    /// <summary>Щелчок по задаче или подсказке: ведомство министра, у партии — экран «Политика».</summary>
    void OpenAgendaPost(string post)
    {
        if (_host?.Snapshot.PlayerCountry is not { } me)
            return;
        if (post == "party")
        {
            OpenPolitics(me);
            return;
        }
        OpenMinistries(me);
        _ministries.SelectPost(post);
    }

    /// <summary>Каждый кадр: новая подсказка министра (если место не занято экраном или окном).</summary>
    void UpdateAgenda(WorldSnapshot snapshot)
    {
        _hintCard.Feed(snapshot, silent: !_agendaFed, hidden: ScreenOpen || DialogOpen);
        _agendaFed = true;
    }

    /// <summary>Дымовой тест: у России 2–3 задачи с текстом, панель их показывает, карточка подсказки открывается.</summary>
    bool SmokeAgenda(WorldSnapshot snapshot)
    {
        var b = _data.AgendaBalance;
        var ok = snapshot.Agenda is { } agenda && agenda.Tasks.Count >= b.MinTasks && agenda.Tasks.Count <= b.MaxTasks
                 && agenda.Tasks.All(t => t.Request.Length > 20 && t.Progress.Contains("цель") && t.Reward.StartsWith("Награда"));
        if (!ok)
            GD.PrintErr($"SMOKE повестка: задач {snapshot.Agenda?.Tasks.Count.ToString() ?? "нет"}");
        HideSideCards();
        ToggleAgenda();
        // Карточка берёт свежий снимок, поэтому сверяем с ним, а не с переданным в проверку.
        ok &= _agendaPanel.Visible && _agendaPanel.Shown == _host!.Snapshot.Agenda?.Tasks.Count;
        ToggleAgenda();
        ok &= !_agendaPanel.Visible;
        _hintCard.Present(snapshot, new AgendaHint(-1, snapshot.Date, "finance", "Проверка подсказки министра.", "good"));
        ok &= _hintCard.Visible && _hintCard.Shown == "Проверка подсказки министра.";
        _hintCard.Visible = false;
        ok &= _data.Agenda.Tasks.Count >= 20 && _data.Agenda.Hints.Count >= 20;
        return ok;
    }
}
