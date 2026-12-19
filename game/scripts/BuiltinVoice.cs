using System.Collections.Concurrent;
using Godot;
using Politeconomy.Sim.Data;
using SherpaOnnx;

namespace Politeconomy.Game;

/// <summary>
/// Встроенные голоса Piper (этап 10.3): нейросеть готовит речь на компьютере игрока движком sherpa-onnx, без интернета.
/// Модели лежат в папке voices рядом с data (их кладёт tools/fetch_voices.py, в архив игры — CI); голос, модели
/// которого нет, не предлагается. Речь готовит отдельный поток: куски текста идут в очередь, готовый звук забирает
/// <see cref="Narrator"/> и играет по порядку, а следующий кусок тем временем уже готовится — пауз между фразами нет.
/// Новая фраза (<see cref="Speak"/>) или <see cref="Cancel"/> отменяют всё, что ещё не прозвучало.
/// MODEL.md, «Озвучка».
/// </summary>
public sealed class BuiltinVoice : IDisposable
{
    sealed record Job(int Generation, BuiltinVoiceRecord Voice, string Text, float Speed);

    /// <summary>Готовый кусок речи: моно, 16 бит.</summary>
    public sealed record Clip(int Generation, byte[] Pcm, int SampleRate);

    readonly string _directory;
    readonly BlockingCollection<Job> _jobs = new();
    readonly ConcurrentQueue<Clip> _ready = new();
    readonly Dictionary<string, OfflineTts> _engines = new(StringComparer.Ordinal);
    readonly Thread _worker;
    int _generation;
    int _pending;

    /// <summary>Встроенные голоса, модели которых есть на диске.</summary>
    public IReadOnlyList<BuiltinVoiceRecord> Available { get; }

    /// <summary>Чем закончилась последняя попытка загрузить голос (для дымового теста и журнала).</summary>
    public string? LastError { get; private set; }

    public BuiltinVoice(string? dataDirectory, IReadOnlyList<BuiltinVoiceRecord> voices)
    {
        _directory = dataDirectory == null ? "" : Path.GetFullPath(Path.Combine(dataDirectory, "..", "voices"));
        Available = voices.Where(v => File.Exists(ModelPath(v)) && File.Exists(Path.Combine(_directory, v.Id, "tokens.txt"))
                                      && Directory.Exists(EspeakPath)).ToList();
        _worker = new Thread(Work) { IsBackground = true, Name = "Piper" };
        if (Available.Count > 0)
            _worker.Start();
    }

    string EspeakPath => Path.Combine(_directory, "espeak-ng-data");
    string ModelPath(BuiltinVoiceRecord v) => Path.Combine(_directory, v.Id, v.Model + ".onnx");

    /// <summary>Идёт ли речь: что-то ещё готовится или ждёт очереди.</summary>
    public bool Busy => Volatile.Read(ref _pending) > 0 || !_ready.IsEmpty;

    /// <summary>Прочесть куски текста голосом voice со скоростью speed (1 — обычная). Прежняя речь отменяется.</summary>
    public void Speak(BuiltinVoiceRecord voice, IEnumerable<string> chunks, double speed)
    {
        var generation = Cancel();
        foreach (var chunk in chunks)
        {
            Interlocked.Increment(ref _pending);
            _jobs.Add(new Job(generation, voice, chunk, (float)speed));
        }
    }

    /// <summary>Отменить всё, что не прозвучало; возвращает номер новой речи.</summary>
    public int Cancel()
    {
        var generation = Interlocked.Increment(ref _generation);
        while (_ready.TryDequeue(out _)) { }
        return generation;
    }

    /// <summary>Следующий готовый кусок текущей речи (куски отменённой речи выбрасываются).</summary>
    public bool TryNext(out Clip clip)
    {
        while (_ready.TryDequeue(out clip!))
            if (clip.Generation == Volatile.Read(ref _generation))
                return true;
        return false;
    }

    /// <summary>Приготовить кусок сразу, в этом потоке (для дымового теста); null — голос не загрузился.</summary>
    public Clip? Render(BuiltinVoiceRecord voice, string text, double speed) =>
        Synthesize(new Job(0, voice, text, (float)speed));

    /// <summary>Звук куска для проигрывателя Godot.</summary>
    public static AudioStreamWav Stream(Clip clip) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = clip.SampleRate,
        Stereo = false,
        Data = clip.Pcm,
    };

    void Work()
    {
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            try
            {
                if (job.Generation != Volatile.Read(ref _generation))
                    continue;
                if (Synthesize(job) is { } clip && job.Generation == Volatile.Read(ref _generation))
                    _ready.Enqueue(clip with { Generation = job.Generation });
            }
            finally
            {
                Interlocked.Decrement(ref _pending);
            }
        }
    }

    Clip? Synthesize(Job job)
    {
        OfflineTts? engine;
        lock (_engines)
            engine = Engine(job.Voice);
        if (engine == null)
            return null;
        OfflineTtsGeneratedAudio audio;
        lock (engine)
            audio = engine.Generate(job.Text, job.Speed, 0);
        var samples = audio.Samples;
        var pcm = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var value = (short)Math.Clamp(samples[i] * 32767f, short.MinValue, short.MaxValue);
            pcm[2 * i] = (byte)value;
            pcm[2 * i + 1] = (byte)(value >> 8);
        }
        return new Clip(job.Generation, pcm, audio.SampleRate);
    }

    OfflineTts? Engine(BuiltinVoiceRecord voice)
    {
        if (_engines.TryGetValue(voice.Id, out var engine))
            return engine;
        try
        {
            var config = new OfflineTtsConfig();
            config.Model.Vits.Model = ModelPath(voice);
            config.Model.Vits.Tokens = Path.Combine(_directory, voice.Id, "tokens.txt");
            config.Model.Vits.DataDir = EspeakPath;
            config.Model.NumThreads = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 4);
            config.MaxNumSentences = 1;
            engine = new OfflineTts(config);
            LastError = null;
        }
        catch (Exception e)
        {
            // Нет библиотеки или модель повреждена: голос молчит, игра идёт дальше.
            LastError = $"{voice.Id}: {e.GetType().Name}: {e.Message}";
            GD.PushWarning("Встроенный голос не загрузился: " + LastError);
            engine = null;
        }
        _engines[voice.Id] = engine!;
        return engine;
    }

    public void Dispose()
    {
        _jobs.CompleteAdding();
        Cancel();
        if (_worker.IsAlive)
            _worker.Join(TimeSpan.FromSeconds(2));
        lock (_engines)
        {
            foreach (var engine in _engines.Values.Where(e => e != null))
                engine.Dispose();
            _engines.Clear();
        }
    }
}
