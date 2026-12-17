namespace FujiOS.Hardware.Can;

using FujiOS.Core.Models;

/// <summary>
/// J1939 CAN frame parser - extracts SPN signals from PGN data
/// </summary>
public sealed class J1939Parser
{
    private readonly SignalDefinition[] _definitions;

    public J1939Parser(SignalDefinition[]? customDefinitions = null)
    {
        var standard = J1939StandardSignals.AllStandardSignals;
        _definitions = customDefinitions != null
            ? [.. standard, .. customDefinitions]
            : standard;
    }

    /// <summary>
    /// Parse all known signals from a CAN frame
    /// </summary>
    public IEnumerable<J1939Signal> Parse(CanFrame frame)
    {
        if (!frame.IsJ1939) yield break;

        foreach (var def in _definitions)
        {
            if (def.Pgn == frame.Pgn)
            {
                var signal = def.Extract(frame);
                if (signal.HasValue)
                    yield return signal.Value;
            }
        }
    }

    /// <summary>
    /// Parse a specific signal by PGN/SPN
    /// </summary>
    public J1939Signal? Parse(CanFrame frame, uint pgn, uint spn)
    {
        if (!frame.IsJ1939 || frame.Pgn != pgn) return null;

        var def = J1939StandardSignals.Find(pgn, spn);
        return def?.Extract(frame);
    }

    /// <summary>
    /// Parse proprietary/OEM signals (Bobcat specific)
    /// </summary>
    public IEnumerable<J1939Signal> ParseProprietary(CanFrame frame, ProprietarySignalMap map)
    {
        if (!frame.IsJ1939) yield break;

        if (map.TryGetValue(frame.Pgn, out var signals))
        {
            foreach (var def in signals)
            {
                var signal = def.Extract(frame);
                if (signal.HasValue)
                    yield return signal.Value;
            }
        }
    }
}

/// <summary>
/// Mapping of proprietary PGNs to signal definitions (populated from BLE log analysis)
/// </summary>
public class ProprietarySignalMap : Dictionary<uint, SignalDefinition[]>
{
    public void Add(uint pgn, params SignalDefinition[] signals)
    {
        if (!ContainsKey(pgn)) base[pgn] = [];
        var list = new List<SignalDefinition>(base[pgn]);
        list.AddRange(signals);
        base[pgn] = list.ToArray();
    }

    /// <summary>
    /// Create map from analyzed BLE log data
    /// </summary>
    public static ProprietarySignalMap FromBleLog(IEnumerable<CanFrame> frames)
    {
        var map = new ProprietarySignalMap();
        // This would be populated after analyzing actual BLE logs
        // Example structure for Bobcat E37:
        /*
        map.Add(61184, new[]
        {
            new SignalDefinition(61184, 520200, "Pump Pressure", 0, 2, 0.5, "kPa"),
            new SignalDefinition(61184, 520201, "Boom Pressure", 2, 2, 0.5, "kPa"),
            new SignalDefinition(61184, 520202, "Arm Pressure", 4, 2, 0.5, "kPa"),
            new SignalDefinition(61184, 520203, "Bucket Pressure", 6, 2, 0.5, "kPa"),
        });
        map.Add(61185, new[]
        {
            new SignalDefinition(61185, 520210, "Swing Pressure", 0, 2, 0.5, "kPa"),
            new SignalDefinition(61185, 520211, "Travel Pressure", 2, 2, 0.5, "kPa"),
        });
        */
        return map;
    }
}

/// <summary>
/// CAN frame statistics for monitoring
/// </summary>
public class CanStatistics
{
    private long _totalFrames;
    private long _j1939Frames;
    private long _errorFrames;
    private readonly Dictionary<uint, long> _pgnCounts = new();
    private DateTime _startTime = DateTime.UtcNow;

    public void RecordFrame(CanFrame frame)
    {
        Interlocked.Increment(ref _totalFrames);
        if (frame.IsJ1939) Interlocked.Increment(ref _j1939Frames);
        if (frame.Flags.HasFlag(CanFrameFlags.ErrorFrame)) Interlocked.Increment(ref _errorFrames);

        if (frame.IsJ1939)
        {
            lock (_pgnCounts)
            {
                _pgnCounts[frame.Pgn] = _pgnCounts.GetValueOrDefault(frame.Pgn) + 1;
            }
        }
    }

    public (long Total, long J1939, long Errors, double FramesPerSec, IReadOnlyDictionary<uint, long> PgnCounts) GetStats()
    {
        var elapsed = DateTime.UtcNow - _startTime;
        return (_totalFrames, _j1939Frames, _errorFrames,
            elapsed.TotalSeconds > 0 ? _totalFrames / elapsed.TotalSeconds : 0,
            new ReadOnlyDictionary<uint, long>(_pgnCounts));
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _totalFrames, 0);
        Interlocked.Exchange(ref _j1939Frames, 0);
        Interlocked.Exchange(ref _errorFrames, 0);
        lock (_pgnCounts) _pgnCounts.Clear();
        _startTime = DateTime.UtcNow;
    }
}