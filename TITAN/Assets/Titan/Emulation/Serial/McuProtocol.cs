using System;
using System.Text;
using Titan.Simulation.Control;

namespace Titan.Emulation.Serial
{
    public enum McuFrameType : byte
    {
        Ping = 0x01,
        Configure = 0x10,
        SetTarget = 0x11,
        SetEnabled = 0x12,
        ClearFaults = 0x13,
        Hello = 0x81,
        Telemetry = 0x90,
        Acknowledge = 0x91,
    }

    public enum McuCommandResult : byte
    {
        Ok = 0,
        BadLength = 1,
        BadValue = 2,
        Unknown = 3,
    }

    /// <summary>Identity the firmware reports after power-up and in answer to a ping.</summary>
    public sealed class McuIdentity
    {
        public McuIdentity(int protocolVersion, int controlRateHz, long coreClockHz, string name)
        {
            ProtocolVersion = protocolVersion;
            ControlRateHz = controlRateHz;
            CoreClockHz = coreClockHz;
            Name = name;
        }

        public int ProtocolVersion { get; }

        public int ControlRateHz { get; }

        public long CoreClockHz { get; }

        public string Name { get; }
    }

    public struct McuTelemetry
    {
        public uint Tick;
        public JointStatusFlags Status;
        public JointFaults Faults;
        public float Angle;
        public float Speed;
        public float CurrentReference;
        public float Current;
        public float BusVoltage;
        public float Temperature;
        public float Duty;

        /// <summary>Longest time from the timer interrupt to the new PWM value since the previous telemetry, s.</summary>
        public float WorstControlTime;

        /// <summary>Frames the firmware dropped because of a wrong length or checksum.</summary>
        public int RejectedFrames;
    }

    /// <summary>
    /// Messages of the serial link to the joint controller. Counterpart: Firmware/src/host_protocol.h and main.c.
    /// All methods write complete frames into a caller-supplied buffer, so sending does not allocate.
    /// </summary>
    public static class McuProtocol
    {
        public const int Version = 1;
        public const int BaudRate = 115200;
        public const byte StartByte = 0xA5;
        public const int MaxPayload = 64;
        public const int MaxFrame = MaxPayload + 5;

        private const int HeaderSize = 3;
        private const int TelemetrySize = 38;
        private const int HelloNameOffset = 8;

        public static int WritePing(byte[] frame) => Finish(frame, McuFrameType.Ping, 0);

        public static int WriteConfigure(byte[] frame, JointControllerConfig config)
        {
            var payload = new LittleEndianWriter(frame, HeaderSize);
            payload.Write((float)config.Inertia);
            payload.Write((float)config.TorquePerAmp);
            payload.Write((float)config.BackEmfPerSpeed);
            payload.Write((float)config.WindingResistance);
            payload.Write((float)config.MaxCurrent);
            payload.Write((float)config.MaxAcceleration);
            payload.Write((float)config.Bandwidth);
            payload.Write((float)config.MaxTemperature);
            return Finish(frame, McuFrameType.Configure, payload.Position - HeaderSize);
        }

        public static int WriteSetTarget(byte[] frame, in JointTarget target)
        {
            var payload = new LittleEndianWriter(frame, HeaderSize);
            payload.Write((byte)target.Mode);
            payload.Write((float)target.Angle);
            payload.Write((float)target.Speed);
            return Finish(frame, McuFrameType.SetTarget, payload.Position - HeaderSize);
        }

        public static int WriteSetEnabled(byte[] frame, bool enabled)
        {
            frame[HeaderSize] = enabled ? (byte)1 : (byte)0;
            return Finish(frame, McuFrameType.SetEnabled, 1);
        }

        public static int WriteClearFaults(byte[] frame) => Finish(frame, McuFrameType.ClearFaults, 0);

        public static bool TryReadTelemetry(byte[] payload, int length, out McuTelemetry telemetry)
        {
            telemetry = default;
            if (length != TelemetrySize)
            {
                return false;
            }

            var reader = new LittleEndianReader(payload, 0);
            telemetry.Tick = reader.ReadUInt32();
            telemetry.Status = (JointStatusFlags)reader.ReadByte();
            telemetry.Faults = (JointFaults)reader.ReadByte();
            telemetry.Angle = reader.ReadSingle();
            telemetry.Speed = reader.ReadSingle();
            telemetry.CurrentReference = reader.ReadSingle();
            telemetry.Current = reader.ReadSingle();
            telemetry.BusVoltage = reader.ReadSingle();
            telemetry.Temperature = reader.ReadSingle();
            telemetry.Duty = reader.ReadSingle();
            telemetry.WorstControlTime = reader.ReadUInt16() * 1e-7f;
            telemetry.RejectedFrames = reader.ReadUInt16();
            return true;
        }

        public static bool TryReadHello(byte[] payload, int length, out McuIdentity identity)
        {
            identity = null;
            if (length < HelloNameOffset)
            {
                return false;
            }

            var reader = new LittleEndianReader(payload, 0);
            int version = reader.ReadUInt16();
            int controlRate = reader.ReadUInt16();
            long coreClock = reader.ReadUInt32();
            string name = Encoding.ASCII.GetString(payload, HelloNameOffset, length - HelloNameOffset);
            identity = new McuIdentity(version, controlRate, coreClock, name);
            return true;
        }

        /// <summary>CRC-16/CCITT-FALSE: polynomial 0x1021, start value 0xFFFF.</summary>
        internal static ushort UpdateCrc(ushort crc, byte value)
        {
            crc ^= (ushort)(value << 8);
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
            }

            return crc;
        }

        private static int Finish(byte[] frame, McuFrameType type, int payloadLength)
        {
            frame[0] = StartByte;
            frame[1] = (byte)payloadLength;
            frame[2] = (byte)type;
            ushort crc = 0xFFFF;
            int end = HeaderSize + payloadLength;
            for (int i = 1; i < end; i++)
            {
                crc = UpdateCrc(crc, frame[i]);
            }

            frame[end] = (byte)crc;
            frame[end + 1] = (byte)(crc >> 8);
            return end + 2;
        }
    }
}
