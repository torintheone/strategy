using Godot;

namespace Politeconomy.Game;

/// <summary>
/// Выход из игры — один на все случаи: меню, крестик окна, дымовой тест, скриншоты. Сначала останавливаются модель и весь
/// звук, движку даётся несколько кадров отпустить записи, собирается мусор C# (объекты прежних сцен после загрузки) — и только
/// потом игра закрывается. Без этого движок разбирал сцену, пока звук ещё играл, и мог упасть уже после выхода (D-431).
/// </summary>
public partial class Main
{
    /// <summary>Кадров между остановкой звука и закрытием: звуковой поток отпускает записи не сразу.</summary>
    const int ExitFrames = 5;

    bool _exiting;

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Exit();
    }

    async void Exit(int code = 0)
    {
        if (_exiting)
            return;
        _exiting = true;
        var tree = GetTree();
        SetProcess(false);
        _host?.Dispose();
        _host = null;
        _music?.Silence();
        _sounds?.Silence();
        _narrator?.Silence();
        for (var i = 0; i < ExitFrames; i++)
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        tree.Quit(code);
    }
}
