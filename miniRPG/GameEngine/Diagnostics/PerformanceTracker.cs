using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace miniRPG.GameEngine.Diagnostics;

public sealed class PerformanceTracker
{
    private readonly TimeSpan _targetDuration;
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly Stopwatch _sessionClock = Stopwatch.StartNew();
    private readonly Stopwatch _bucketClock = Stopwatch.StartNew();
    private readonly List<PerformanceSecondSample> _samples = new();
    private readonly string _outputDirectory;
    private readonly string _outputFilePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private readonly TimeSpan _initialCpuTime;
    private readonly long _initialAllocatedBytes;
    private readonly int _initialGen0Collections;
    private readonly int _initialGen1Collections;
    private readonly int _initialGen2Collections;
    private readonly long _initialManagedBytes;
    private readonly long _initialWorkingSetBytes;
    private readonly long _initialPrivateMemoryBytes;
    private readonly long _initialVirtualMemoryBytes;
    private readonly int _initialThreadCount;
    private readonly int _initialHandleCount;

    private bool _completed;
    private bool _saved;

    private int _frameCount;
    private double _frameTimeSumMs;
    private double _updateTimeSumMs;
    private double _renderTimeSumMs;
    private double _minFrameTimeMs = double.MaxValue;
    private double _maxFrameTimeMs;
    private double _minUpdateTimeMs = double.MaxValue;
    private double _maxUpdateTimeMs;
    private double _minRenderTimeMs = double.MaxValue;
    private double _maxRenderTimeMs;
    private long _peakManagedBytes;
    private long _peakWorkingSetBytes;
    private long _peakPrivateMemoryBytes;
    private long _peakVirtualMemoryBytes;

    private int _bucketFrameCount;
    private double _bucketFrameTimeSumMs;
    private double _bucketUpdateTimeSumMs;
    private double _bucketRenderTimeSumMs;
    private double _bucketMinFrameTimeMs = double.MaxValue;
    private double _bucketMaxFrameTimeMs;
    private TimeSpan _bucketCpuStartTime;
    private long _bucketAllocatedBytesStart;
    private int _bucketGen0Start;
    private int _bucketGen1Start;
    private int _bucketGen2Start;
    private TimeSpan _bucketElapsedStart;

    public PerformanceTracker(float targetDurationSeconds)
    {
        if (targetDurationSeconds <= 0f)
        {
            _outputDirectory = string.Empty;
            _outputFilePath = string.Empty;
            _targetDuration = TimeSpan.Zero;
            _completed = true;
            return;
        }

        _targetDuration = TimeSpan.FromSeconds(targetDurationSeconds);
        _outputDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "performance");
        _outputFilePath = Path.Combine(_outputDirectory, $"log_{DateTime.Now:yyyy_MM_dd}.json");

        _initialCpuTime = _process.TotalProcessorTime;
        _initialAllocatedBytes = GC.GetTotalAllocatedBytes(false);
        _initialGen0Collections = GC.CollectionCount(0);
        _initialGen1Collections = GC.CollectionCount(1);
        _initialGen2Collections = GC.CollectionCount(2);
        _initialManagedBytes = GC.GetTotalMemory(false);
        _initialWorkingSetBytes = _process.WorkingSet64;
        _initialPrivateMemoryBytes = _process.PrivateMemorySize64;
        _initialVirtualMemoryBytes = _process.VirtualMemorySize64;
        _initialThreadCount = _process.Threads.Count;
        _initialHandleCount = SafeHandleCount(_process);

        _peakManagedBytes = _initialManagedBytes;
        _peakWorkingSetBytes = _initialWorkingSetBytes;
        _peakPrivateMemoryBytes = _initialPrivateMemoryBytes;
        _peakVirtualMemoryBytes = _initialVirtualMemoryBytes;

        _bucketCpuStartTime = _initialCpuTime;
        _bucketAllocatedBytesStart = _initialAllocatedBytes;
        _bucketGen0Start = _initialGen0Collections;
        _bucketGen1Start = _initialGen1Collections;
        _bucketGen2Start = _initialGen2Collections;
        _bucketElapsedStart = TimeSpan.Zero;
    }

    public bool IsCompleted => _completed;
    public bool HasData => _frameCount > 0;
    public TimeSpan Elapsed => _sessionClock.Elapsed;
    public float TargetDurationSeconds => (float)_targetDuration.TotalSeconds;

    public void RecordFrame(double frameTimeMs, double updateTimeMs, double renderTimeMs)
    {
        if (_completed)
            return;

        _frameCount++;
        _frameTimeSumMs += frameTimeMs;
        _updateTimeSumMs += updateTimeMs;
        _renderTimeSumMs += renderTimeMs;

        _minFrameTimeMs = Math.Min(_minFrameTimeMs, frameTimeMs);
        _maxFrameTimeMs = Math.Max(_maxFrameTimeMs, frameTimeMs);
        _minUpdateTimeMs = Math.Min(_minUpdateTimeMs, updateTimeMs);
        _maxUpdateTimeMs = Math.Max(_maxUpdateTimeMs, updateTimeMs);
        _minRenderTimeMs = Math.Min(_minRenderTimeMs, renderTimeMs);
        _maxRenderTimeMs = Math.Max(_maxRenderTimeMs, renderTimeMs);

        var managedBytes = GC.GetTotalMemory(false);
        _peakManagedBytes = Math.Max(_peakManagedBytes, managedBytes);

        _process.Refresh();
        _peakWorkingSetBytes = Math.Max(_peakWorkingSetBytes, _process.WorkingSet64);
        _peakPrivateMemoryBytes = Math.Max(_peakPrivateMemoryBytes, _process.PrivateMemorySize64);
        _peakVirtualMemoryBytes = Math.Max(_peakVirtualMemoryBytes, _process.VirtualMemorySize64);

        _bucketFrameCount++;
        _bucketFrameTimeSumMs += frameTimeMs;
        _bucketUpdateTimeSumMs += updateTimeMs;
        _bucketRenderTimeSumMs += renderTimeMs;
        _bucketMinFrameTimeMs = Math.Min(_bucketMinFrameTimeMs, frameTimeMs);
        _bucketMaxFrameTimeMs = Math.Max(_bucketMaxFrameTimeMs, frameTimeMs);

        if (_sessionClock.Elapsed - _bucketElapsedStart >= TimeSpan.FromSeconds(1))
            FlushBucket();

        if (_sessionClock.Elapsed >= _targetDuration)
            _completed = true;
    }

    public bool TrySave(bool force = false)
    {
        if (_saved)
            return false;

        if (!force && !_completed && _targetDuration > TimeSpan.Zero)
            return false;

        if (!HasData)
            return false;

        FlushBucket();

        try
        {
            Directory.CreateDirectory(_outputDirectory);

            var dailyLog = LoadOrCreateDailyLog();
            dailyLog.Entries.Add(BuildEntry());

            var json = JsonSerializer.Serialize(dailyLog, _jsonOptions);
            WriteAtomic(_outputFilePath, json);

            Console.WriteLine($"[PerformanceTracker] Saved {dailyLog.Entries.Count} log entr{(dailyLog.Entries.Count == 1 ? "y" : "ies")} to {_outputFilePath}");
            _saved = true;
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[PerformanceTracker] Failed to write log: {ex.Message}");
            return false;
        }
    }

    private PerformanceDailyLog LoadOrCreateDailyLog()
    {
        if (!File.Exists(_outputFilePath))
        {
            return new PerformanceDailyLog
            {
                Date = DateTime.Now.ToString("yyyy_MM_dd"),
                Entries = new List<PerformanceLogEntry>()
            };
        }

        try
        {
            var json = File.ReadAllText(_outputFilePath);
            var existing = JsonSerializer.Deserialize<PerformanceDailyLog>(json, _jsonOptions);
            if (existing != null && existing.Entries != null)
                return existing;
        }
        catch
        {
            // If the existing file is invalid, we intentionally start a fresh log.
        }

        return new PerformanceDailyLog
        {
            Date = DateTime.Now.ToString("yyyy_MM_dd"),
            Entries = new List<PerformanceLogEntry>()
        };
    }

    private void FlushBucket()
    {
        if (_bucketFrameCount == 0)
        {
            _bucketCpuStartTime = _process.TotalProcessorTime;
            _bucketAllocatedBytesStart = GC.GetTotalAllocatedBytes(false);
            _bucketGen0Start = GC.CollectionCount(0);
            _bucketGen1Start = GC.CollectionCount(1);
            _bucketGen2Start = GC.CollectionCount(2);
            _bucketElapsedStart = _sessionClock.Elapsed;
            _bucketMinFrameTimeMs = double.MaxValue;
            _bucketMaxFrameTimeMs = 0;
            return;
        }

        var bucketElapsed = Math.Max((_sessionClock.Elapsed - _bucketElapsedStart).TotalSeconds, 0.000001);
        var cpuDelta = _process.TotalProcessorTime - _bucketCpuStartTime;
        var cpuCoreEquivalent = cpuDelta.TotalSeconds / bucketElapsed;
        var cpuPercentOfAllCores = cpuCoreEquivalent / Environment.ProcessorCount * 100.0;

        _samples.Add(new PerformanceSecondSample
        {
            ElapsedSeconds = Math.Round(_sessionClock.Elapsed.TotalSeconds, 3),
            Frames = _bucketFrameCount,
            AverageFps = Math.Round(_bucketFrameCount / bucketElapsed, 3),
            AverageFrameTimeMs = Math.Round(_bucketFrameTimeSumMs / _bucketFrameCount, 3),
            MinFrameTimeMs = Math.Round(_bucketMinFrameTimeMs, 3),
            MaxFrameTimeMs = Math.Round(_bucketMaxFrameTimeMs, 3),
            AverageUpdateTimeMs = Math.Round(_bucketUpdateTimeSumMs / _bucketFrameCount, 3),
            AverageRenderTimeMs = Math.Round(_bucketRenderTimeSumMs / _bucketFrameCount, 3),
            CpuCoreEquivalent = Math.Round(cpuCoreEquivalent, 4),
            CpuPercentOfAllCores = Math.Round(cpuPercentOfAllCores, 3),
            AllocatedBytesDelta = GC.GetTotalAllocatedBytes(false) - _bucketAllocatedBytesStart,
            ManagedMemoryBytes = GC.GetTotalMemory(false),
            WorkingSetBytes = _process.WorkingSet64,
            PrivateMemoryBytes = _process.PrivateMemorySize64,
            VirtualMemoryBytes = _process.VirtualMemorySize64,
            Gen0CollectionsDelta = GC.CollectionCount(0) - _bucketGen0Start,
            Gen1CollectionsDelta = GC.CollectionCount(1) - _bucketGen1Start,
            Gen2CollectionsDelta = GC.CollectionCount(2) - _bucketGen2Start
        });

        _bucketFrameCount = 0;
        _bucketFrameTimeSumMs = 0;
        _bucketUpdateTimeSumMs = 0;
        _bucketRenderTimeSumMs = 0;
        _bucketMinFrameTimeMs = double.MaxValue;
        _bucketMaxFrameTimeMs = 0;
        _bucketCpuStartTime = _process.TotalProcessorTime;
        _bucketAllocatedBytesStart = GC.GetTotalAllocatedBytes(false);
        _bucketGen0Start = GC.CollectionCount(0);
        _bucketGen1Start = GC.CollectionCount(1);
        _bucketGen2Start = GC.CollectionCount(2);
        _bucketElapsedStart = _sessionClock.Elapsed;
    }

    private PerformanceLogEntry BuildEntry()
    {
        var totalSeconds = Math.Max(_sessionClock.Elapsed.TotalSeconds, 0.000001);
        var cpuDelta = _process.TotalProcessorTime - _initialCpuTime;
        var cpuCoreEquivalent = cpuDelta.TotalSeconds / totalSeconds;
        var cpuPercentOfAllCores = cpuCoreEquivalent / Environment.ProcessorCount * 100.0;
        var avgFrameMs = _frameTimeSumMs / _frameCount;
        var avgUpdateMs = _updateTimeSumMs / _frameCount;
        var avgRenderMs = _renderTimeSumMs / _frameCount;

        _process.Refresh();

        return new PerformanceLogEntry
        {
            RunId = Guid.NewGuid().ToString("N"),
            StartedAtUtc = _startedAtUtc,
            FinishedAtUtc = DateTimeOffset.UtcNow,
            DurationSeconds = Math.Round(totalSeconds, 3),
            TargetDurationSeconds = Math.Round(_targetDuration.TotalSeconds, 3),
            Summary = new PerformanceSummary
            {
                Frames = _frameCount,
                AverageFps = Math.Round(_frameCount / totalSeconds, 3),
                AverageFrameTimeMs = Math.Round(avgFrameMs, 3),
                MinFrameTimeMs = Math.Round(_minFrameTimeMs, 3),
                MaxFrameTimeMs = Math.Round(_maxFrameTimeMs, 3),
                AverageUpdateTimeMs = Math.Round(avgUpdateMs, 3),
                MinUpdateTimeMs = Math.Round(_minUpdateTimeMs, 3),
                MaxUpdateTimeMs = Math.Round(_maxUpdateTimeMs, 3),
                AverageRenderTimeMs = Math.Round(avgRenderMs, 3),
                MinRenderTimeMs = Math.Round(_minRenderTimeMs, 3),
                MaxRenderTimeMs = Math.Round(_maxRenderTimeMs, 3),
                CpuCoreEquivalent = Math.Round(cpuCoreEquivalent, 4),
                CpuPercentOfAllCores = Math.Round(cpuPercentOfAllCores, 3),
                ManagedMemoryBytesStart = _initialManagedBytes,
                ManagedMemoryBytesPeak = _peakManagedBytes,
                ManagedMemoryBytesEnd = GC.GetTotalMemory(false),
                WorkingSetBytesStart = _initialWorkingSetBytes,
                WorkingSetBytesPeak = Math.Max(_peakWorkingSetBytes, _process.WorkingSet64),
                WorkingSetBytesEnd = _process.WorkingSet64,
                PrivateMemoryBytesStart = _initialPrivateMemoryBytes,
                PrivateMemoryBytesPeak = Math.Max(_peakPrivateMemoryBytes, _process.PrivateMemorySize64),
                PrivateMemoryBytesEnd = _process.PrivateMemorySize64,
                VirtualMemoryBytesStart = _initialVirtualMemoryBytes,
                VirtualMemoryBytesPeak = Math.Max(_peakVirtualMemoryBytes, _process.VirtualMemorySize64),
                VirtualMemoryBytesEnd = _process.VirtualMemorySize64,
                AllocatedBytesStart = _initialAllocatedBytes,
                AllocatedBytesEnd = GC.GetTotalAllocatedBytes(false),
                Gen0CollectionsStart = _initialGen0Collections,
                Gen0CollectionsEnd = GC.CollectionCount(0),
                Gen1CollectionsStart = _initialGen1Collections,
                Gen1CollectionsEnd = GC.CollectionCount(1),
                Gen2CollectionsStart = _initialGen2Collections,
                Gen2CollectionsEnd = GC.CollectionCount(2),
                ThreadCountStart = _initialThreadCount,
                ThreadCountEnd = _process.Threads.Count,
                HandleCountStart = _initialHandleCount,
                HandleCountEnd = SafeHandleCount(_process),
                ProcessorCount = Environment.ProcessorCount,
                RuntimeDescription = RuntimeInformation.FrameworkDescription,
                OsDescription = RuntimeInformation.OSDescription
            },
            PerSecondSamples = new List<PerformanceSecondSample>(_samples)
        };
    }

    private static void WriteAtomic(string path, string content)
    {
        var tempPath = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(tempPath, content);

        if (File.Exists(path))
        {
            File.Copy(tempPath, path, true);
            File.Delete(tempPath);
            return;
        }

        File.Move(tempPath, path);
    }

    private static int SafeHandleCount(Process process)
    {
        try
        {
            return process.HandleCount;
        }
        catch
        {
            return -1;
        }
    }
}

public sealed class PerformanceDailyLog
{
    public required string Date { get; set; }
    public required List<PerformanceLogEntry> Entries { get; set; }
}

public sealed class PerformanceLogEntry
{
    public required string RunId { get; set; }
    public required DateTimeOffset StartedAtUtc { get; set; }
    public required DateTimeOffset FinishedAtUtc { get; set; }
    public required double DurationSeconds { get; set; }
    public required double TargetDurationSeconds { get; set; }
    public required PerformanceSummary Summary { get; set; }
    public required List<PerformanceSecondSample> PerSecondSamples { get; set; }
}

public sealed class PerformanceSummary
{
    public required int Frames { get; set; }
    public required double AverageFps { get; set; }
    public required double AverageFrameTimeMs { get; set; }
    public required double MinFrameTimeMs { get; set; }
    public required double MaxFrameTimeMs { get; set; }
    public required double AverageUpdateTimeMs { get; set; }
    public required double MinUpdateTimeMs { get; set; }
    public required double MaxUpdateTimeMs { get; set; }
    public required double AverageRenderTimeMs { get; set; }
    public required double MinRenderTimeMs { get; set; }
    public required double MaxRenderTimeMs { get; set; }
    public required double CpuCoreEquivalent { get; set; }
    public required double CpuPercentOfAllCores { get; set; }
    public required long ManagedMemoryBytesStart { get; set; }
    public required long ManagedMemoryBytesPeak { get; set; }
    public required long ManagedMemoryBytesEnd { get; set; }
    public required long WorkingSetBytesStart { get; set; }
    public required long WorkingSetBytesPeak { get; set; }
    public required long WorkingSetBytesEnd { get; set; }
    public required long PrivateMemoryBytesStart { get; set; }
    public required long PrivateMemoryBytesPeak { get; set; }
    public required long PrivateMemoryBytesEnd { get; set; }
    public required long VirtualMemoryBytesStart { get; set; }
    public required long VirtualMemoryBytesPeak { get; set; }
    public required long VirtualMemoryBytesEnd { get; set; }
    public required long AllocatedBytesStart { get; set; }
    public required long AllocatedBytesEnd { get; set; }
    public required int Gen0CollectionsStart { get; set; }
    public required int Gen0CollectionsEnd { get; set; }
    public required int Gen1CollectionsStart { get; set; }
    public required int Gen1CollectionsEnd { get; set; }
    public required int Gen2CollectionsStart { get; set; }
    public required int Gen2CollectionsEnd { get; set; }
    public required int ThreadCountStart { get; set; }
    public required int ThreadCountEnd { get; set; }
    public required int HandleCountStart { get; set; }
    public required int HandleCountEnd { get; set; }
    public required int ProcessorCount { get; set; }
    public required string RuntimeDescription { get; set; }
    public required string OsDescription { get; set; }
}

public sealed class PerformanceSecondSample
{
    public required double ElapsedSeconds { get; set; }
    public required int Frames { get; set; }
    public required double AverageFps { get; set; }
    public required double AverageFrameTimeMs { get; set; }
    public required double MinFrameTimeMs { get; set; }
    public required double MaxFrameTimeMs { get; set; }
    public required double AverageUpdateTimeMs { get; set; }
    public required double AverageRenderTimeMs { get; set; }
    public required double CpuCoreEquivalent { get; set; }
    public required double CpuPercentOfAllCores { get; set; }
    public required long AllocatedBytesDelta { get; set; }
    public required long ManagedMemoryBytes { get; set; }
    public required long WorkingSetBytes { get; set; }
    public required long PrivateMemoryBytes { get; set; }
    public required long VirtualMemoryBytes { get; set; }
    public required int Gen0CollectionsDelta { get; set; }
    public required int Gen1CollectionsDelta { get; set; }
    public required int Gen2CollectionsDelta { get; set; }
}



