namespace FujiOS.Core.Models;

/// <summary>
/// Parsed J1939 signal with physical value and metadata
/// </summary>
public readonly record struct J1939Signal(
    uint Pgn,
    uint Spn,
    string Name,
    double RawValue,
    double PhysicalValue,
    string Unit,
    string? Description = null,
    DateTime Timestamp = default,
    SignalQuality Quality = SignalQuality.Good
)
{
    public J1939Signal(uint pgn, uint spn, string name, double rawValue, double physicalValue, string unit)
        : this(pgn, spn, name, rawValue, physicalValue, unit, null, DateTime.UtcNow, SignalQuality.Good) { }

    public override string ToString() => $"{Name} (SPN {Spn}/PGN {Pgn}): {PhysicalValue:F2} {Unit} [Raw: {RawValue}]";
}

public enum SignalQuality : byte
{
    Good = 0,
    Stale = 1,        // No update for > threshold
    Invalid = 2,      // Checksum/range error
    Unavailable = 3,  // Sensor disconnected
    Substitute = 4,   // Using fallback value
}

/// <summary>
/// Bobcat E37 / J1939 Standard Signal Definitions
/// Reference: SAE J1939-71, Bobcat service manuals
/// </summary>
public static class J1939StandardSignals
{
    // Engine Parameters (PGN 65266 = 0xFEE6)
    public static readonly SignalDefinition EngineSpeed = new(
        Pgn: 65266, Spn: 190, Name: "Engine Speed",
        Offset: 0, Length: 2, Factor: 0.125, Unit: "RPM",
        Min: 0, Max: 8031.875, Description: "Engine rotational speed"
    );

    public static readonly SignalDefinition EngineTorque = new(
        Pgn: 65266, Spn: 512, Name: "Driver's Demand Engine Torque",
        Offset: 2, Length: 1, Factor: 1, Unit: "%", OffsetValue: -125,
        Min: -125, Max: 130, Description: "Requested torque"
    );

    // Engine Temperature (PGN 65265 = 0xFEE5)
    public static readonly SignalDefinition CoolantTemp = new(
        Pgn: 65265, Spn: 110, Name: "Engine Coolant Temperature",
        Offset: 1, Length: 1, Factor: 1, Unit: "°C", OffsetValue: -40,
        Min: -40, Max: 210, Description: "Coolant temperature"
    );

    public static readonly SignalDefinition OilTemp = new(
        Pgn: 65265, Spn: 175, Name: "Engine Oil Temperature",
        Offset: 2, Length: 1, Factor: 1, Unit: "°C", OffsetValue: -40,
        Min: -40, Max: 210
    );

    // Fuel (PGN 65263 = 0xFEE3)
    public static readonly SignalDefinition FuelLevel = new(
        Pgn: 65263, Spn: 96, Name: "Fuel Level",
        Offset: 1, Length: 1, Factor: 0.4, Unit: "%",
        Min: 0, Max: 100, Description: "Fuel tank level"
    );

    public static readonly SignalDefinition FuelRate = new(
        Pgn: 65263, Spn: 183, Name: "Fuel Rate",
        Offset: 2, Length: 2, Factor: 0.05, Unit: "L/h",
        Min: 0, Max: 3212.75
    );

    // Electrical (PGN 65264 = 0xFEE4)
    public static readonly SignalDefinition BatteryVoltage = new(
        Pgn: 65264, Spn: 168, Name: "Battery Potential",
        Offset: 0, Length: 2, Factor: 0.05, Unit: "V",
        Min: 0, Max: 3212.75
    );

    // Hydraulic Pressures (Proprietary PGNs - Bobcat specific)
    // These are typical for excavators; actual PGNs from BLE log
    public static readonly SignalDefinition HydraulicPumpPressure = new(
        Pgn: 61184, Spn: 520200, Name: "Hydraulic Pump Pressure",
        Offset: 0, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000, Description: "Main pump pressure"
    );

    public static readonly SignalDefinition BoomPressure = new(
        Pgn: 61184, Spn: 520201, Name: "Boom Cylinder Pressure",
        Offset: 2, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000
    );

    public static readonly SignalDefinition ArmPressure = new(
        Pgn: 61184, Spn: 520202, Name: "Arm Cylinder Pressure",
        Offset: 4, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000
    );

    public static readonly SignalDefinition BucketPressure = new(
        Pgn: 61184, Spn: 520203, Name: "Bucket Cylinder Pressure",
        Offset: 6, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000
    );

    public static readonly SignalDefinition SwingPressure = new(
        Pgn: 61185, Spn: 520210, Name: "Swing Motor Pressure",
        Offset: 0, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000
    );

    public static readonly SignalDefinition TravelPressure = new(
        Pgn: 61185, Spn: 520211, Name: "Travel Motor Pressure",
        Offset: 2, Length: 2, Factor: 0.5, Unit: "kPa",
        Min: 0, Max: 50000
    );

    // Machine Hours (PGN 65253 = 0xFEDD)
    public static readonly SignalDefinition TotalEngineHours = new(
        Pgn: 65253, Spn: 247, Name: "Total Engine Hours",
        Offset: 0, Length: 4, Factor: 0.05, Unit: "hr",
        Min: 0, Max: 210554060, Description: "Accumulated engine hours"
    );

    // Vehicle Speed (PGN 65265 = 0xFEE5)
    public static readonly SignalDefinition VehicleSpeed = new(
        Pgn: 65265, Spn: 84, Name: "Wheel-Based Vehicle Speed",
        Offset: 3, Length: 2, Factor: 0.00390625, Unit: "km/h",
        Min: 0, Max: 250.996
    );

    // DTC / Diagnostics (PGN 65226 = 0xFEC2 - DM1)
    public static readonly SignalDefinition DtcLampStatus = new(
        Pgn: 65226, Spn: 1213, Name: "DTC Lamp Status",
        Offset: 0, Length: 1, Factor: 1, Unit: "",
        Min: 0, Max: 255, Description: "MIL/Amber/Red/Protect lamps"
    );

    /// <summary>
    /// All standard signals for easy iteration
    /// </summary>
    public static readonly SignalDefinition[] AllStandardSignals = new[]
    {
        EngineSpeed, EngineTorque, CoolantTemp, OilTemp,
        FuelLevel, FuelRate, BatteryVoltage,
        HydraulicPumpPressure, BoomPressure, ArmPressure, BucketPressure,
        SwingPressure, TravelPressure,
        TotalEngineHours, VehicleSpeed, DtcLampStatus
    };

    /// <summary>
    /// Lookup by PGN+SPN
    /// </summary>
    public static SignalDefinition? Find(uint pgn, uint spn) =>
        AllStandardSignals.FirstOrDefault(s => s.Pgn == pgn && s.Spn == spn);
}

/// <summary>
/// Definition of how to extract a signal from raw CAN data
/// </summary>
public readonly record struct SignalDefinition(
    uint Pgn,
    uint Spn,
    string Name,
    int Offset,           // Byte offset in PGN data (0-7)
    int Length,           // Length in bytes (1-4)
    double Factor,        // Multiplier: physical = raw * factor + offset
    string Unit,
    double OffsetValue = 0,
    double Min = double.MinValue,
    double Max = double.MaxValue,
    string? Description = null
)
{
    /// <summary>Extract signal from CAN frame data</summary>
    public J1939Signal? Extract(CanFrame frame, DateTime? timestamp = null)
    {
        if (frame.Pgn != Pgn) return null;
        if (frame.Data.Length < Offset + Length) return null;

        ulong raw = 0;
        for (int i = 0; i < Length; i++)
        {
            raw |= (ulong)frame.Data[Offset + i] << (i * 8);
        }

        double physical = raw * Factor + OffsetValue;
        var quality = physical < Min || physical > Max ? SignalQuality.Invalid : SignalQuality.Good;

        return new J1939Signal(Pgn, Spn, Name, raw, physical, Unit, Description, timestamp ?? frame.Timestamp, quality);
    }
}