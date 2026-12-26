using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Save;

namespace Politeconomy.Game;

/// <summary>
/// Смена стиля интерфейса (часть 11.1). Цвета берутся при построении экранов, поэтому стиль меняется перезапуском сцены (D-337):
/// партия записывается во временный файл, загружается обратно, и снова открываются настройки. Вид карты сохраняется.
/// </summary>
public partial class Main
{
    /// <summary>Что вернуть после перезапуска сцены.</summary>
    sealed record StyleReturn(bool InGame, bool Paused, int Speed, Vector2 Camera, float Zoom, string Mode);

    static StyleReturn? _styleReturn;
    static readonly string StyleSave = ProjectSettings.GlobalizePath("user://style-switch.save");

    void ChangeStyle(string style)
    {
        if (_host == null)
            return;
        var snapshot = _host.Snapshot;
        var back = new StyleReturn(_menu.InGame, _pausedBeforeMenu, snapshot.Speed, _camera.Position, _camera.ZoomLevel, _mode.Mode.Id);
        if (!_menu.InGame)
        {
            // Партии ещё нет — сохранять нечего.
            RebuildWithStyle(style, back, null);
            return;
        }
        _host.Post(world =>
        {
            var json = SaveGame.Serialize(world);
            Task.Run(() =>
            {
                try
                {
                    SaveGame.WriteSerialized(json, StyleSave);
                    _uiQueue.Enqueue(() => RebuildWithStyle(style, back, StyleSave));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    _uiQueue.Enqueue(() => _toasts.Push("Не удалось сменить стиль: " + e.Message));
                }
            });
        });
    }

    void RebuildWithStyle(string style, StyleReturn back, string? save)
    {
        GameSettings.Style = style;
        _styleReturn = back;
        PendingLoad = save;
        _host?.Dispose();
        _host = null;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>После перезапуска: та же карта, та же скорость, открытые настройки. true — вместо обычного начала.</summary>
    bool RestoreAfterStyle()
    {
        if (_styleReturn is not { } back)
            return false;
        _styleReturn = null;
        if (File.Exists(StyleSave))
            File.Delete(StyleSave);
        _host!.SetSpeed(back.Speed);
        SetMode(_data.MapModes.Modes.First(m => m.Id == back.Mode));
        _camera.SetView(back.Camera, back.Zoom);
        OpenMenu(back.InGame);
        _pausedBeforeMenu = back.Paused;
        _settings.Open();
        return true;
    }
}
