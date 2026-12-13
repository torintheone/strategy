namespace Politeconomy.Sim.Audio;

/// <summary>Звуки, которые проигрывает игра (файлы game/audio/sfx/&lt;id&gt;.ogg, описание — data/music.json → sounds).</summary>
public static class Sounds
{
    public const string Click = "click";
    public const string Open = "open";
    public const string Crowd = "crowd";
    public const string Applause = "applause";
    public const string Typewriter = "typewriter";

    /// <summary>Все звуки, которые использует игра: каждый должен быть в data/music.json.</summary>
    public static readonly IReadOnlyList<string> Used = [Click, Open, Crowd, Applause, Typewriter];
}
