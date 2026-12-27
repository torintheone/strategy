namespace Politeconomy.Sim.Data;

// Музыка и звуки. Поля описаны в data/README.md, смысл — в MODEL.md, «Музыка и звуки».

/// <summary>data/music.json: записи музыки по настроениям и звуки игры — что это, откуда и под какой лицензией.</summary>
public sealed record MusicFile(IReadOnlyList<MusicTrackRecord> Tracks, IReadOnlyList<SoundRecord> Sounds);

/// <summary>
/// Запись: id (файл game/audio/music/&lt;id&gt;.ogg), настроение (<see cref="Audio.MusicMoods"/>), композитор, название,
/// исполнитель, лицензия и страница источника. Пока файла нет, запись пропускается.
/// </summary>
public sealed record MusicTrackRecord(string Id, string Mood, string Composer, string Title, string Performer, string License, string Source);

/// <summary>Звук: id (файл game/audio/sfx/&lt;id&gt;.ogg), где звучит, откуда (как сделан) и лицензия.</summary>
public sealed record SoundRecord(string Id, string Place, string Source, string License);

/// <summary>
/// Музыка из data/balance.json (раздел music): когда звучит тема кризиса (рост ВВП ниже CrisisGrowth, беспорядки
/// выше CrisisUnrest или одобрение ниже CrisisApproval), тема ночи выборов (за ElectionDaysBefore дней до выборов
/// и ElectionDaysAfter после), сколько секунд длится смена темы (Crossfade) и тишина между записями (Pause, от и до).
/// MODEL.md, «Музыка и звуки».
/// </summary>
public sealed class MusicBalance
{
    public double CrisisGrowth { get; init; } = -2;
    public double CrisisUnrest { get; init; } = 35;
    public double CrisisApproval { get; init; } = 25;
    public int ElectionDaysBefore { get; init; } = 10;
    public int ElectionDaysAfter { get; init; } = 3;
    public double Crossfade { get; init; } = 4;
    public IReadOnlyList<double> Pause { get; init; } = [6, 20];
    /// <summary>Громкость музыки, пока звучит реплика: доля от обычной.</summary>
    public double VoiceLevel { get; init; } = 0.35;
}
