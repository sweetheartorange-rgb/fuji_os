namespace FujiOS.Core.Models;

/// <summary>
/// Raw CAN frame received from BLE/Serial interface
/// </summary>
public readonly record struct CanFrame(
    uint CanId,
    byte[] Data,
    DateTime Timestamp = default,
    CanFrameFlags Flags = CanFrameFlags.None
)
{
    public CanFrame(uint canId, byte[] data) : this(canId, data, DateTime.UtcNow, CanFrameFlags.None) { }

    /// <summary>J1939 PGN (Parameter Group Number) extracted from 29-bit CAN ID</summary>
    public uint Pgn => (CanId >> 8) & 0x3FFFF;

    /// <summary>J1939 Source Address (last 8 bits of CAN ID)</summary>
    public byte SourceAddress => (byte)(CanId & 0xFF);

    /// <summary>J1939 Priority (top 3 bits of CAN ID)</summary>
    public byte Priority => (byte)((CanId >> 26) & 0x7);

    /// <summary>Data Length Code (0-8)</summary>
    public byte Dlc => (byte)Math.Min(Data.Length, 8);

    /// <summary>Check if this is an extended (29-bit) CAN frame</summary>
    public bool IsExtended => CanId > 0x7FF;

    /// <summary>Check if this is a J1939 frame (29-bit with PGN >= 0)</summary>
    public bool IsJ1939 => IsExtended;

    /// <summary>Get data as hex string</summary>
    public string DataHex => BitConverter.ToString(Data).Replace("-", " ");

    /// <summary>Get CAN ID as hex string (8 digits for extended)</summary>
    public string CanIdHex => IsExtended ? $"0x{CanId:X8}" : $"0x{CanId:X3}";

    public override string ToString() => $"{Timestamp:HH:mm:ss.fff} {CanIdHex} [{Dlc}] {DataHex}";
}

[Flags]
public enum CanFrameFlags : byte
{
    None = 0,
    ErrorFrame = 1 << 0,
    RemoteFrame = 1 << 1,
    FdFrame = 1 << 2,
    BitrateSwitch = 1 << 3,
    Loopback = 1 << 4,
}