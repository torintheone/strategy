using Godot;
using Politeconomy.Sim.Audio;

namespace Politeconomy.Game;

/// <summary>
/// Звуки игры (часть 8.3) из game/audio/sfx/&lt;id&gt;.ogg на шине «Effects»: щелчок любой кнопки (подключается сам,
/// когда кнопка появляется в дереве), открытие экрана, толпа, аплодисменты, печатная машинка. Несколько звуков могут
/// звучать одновременно.
/// </summary>
public partial class SoundBoard : Node
{
    const string Folder = "res://audio/sfx/";
    const int Voices = 4;

    readonly List<AudioStreamPlayer> _players = [];
    readonly Dictionary<string, AudioStream?> _streams = new(StringComparer.Ordinal);
    int _next;

    /// <summary>Последний звук, который просили сыграть, и сколько всего — для дымового теста.</summary>
    public string? Last { get; private set; }
    public int Played { get; private set; }

    public void Setup()
    {
        for (var i = 0; i < Voices; i++)
        {
            var player = new AudioStreamPlayer { Bus = "Effects" };
            AddChild(player);
            _players.Add(player);
        }
        var tree = GetTree();
        tree.NodeAdded += Hook;
        foreach (var node in tree.Root.FindChildren("*", "BaseButton", true, false))
            Hook(node);
    }

    void Hook(Node node)
    {
        if (node is BaseButton button)
            button.Pressed += () => Play(Sounds.Click);
    }

    public bool Has(string id) => Stream(id) != null;

    AudioStream? Stream(string id)
    {
        if (!_streams.TryGetValue(id, out var stream))
        {
            var path = Folder + id + ".ogg";
            _streams[id] = stream = ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStream>(path) : null;
        }
        return stream;
    }

    /// <summary>Перед выходом из игры: замолчать и отпустить звуки.</summary>
    public void Silence()
    {
        foreach (var player in _players)
        {
            player.Stop();
            player.Stream = null;
        }
        _streams.Clear();
    }

    public void Play(string id, float volumeDb = 0)
    {
        Last = id;
        Played++;
        if (Stream(id) is not { } stream)
            return;
        var player = _players[_next];
        _next = (_next + 1) % _players.Count;
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.Play();
    }
}
