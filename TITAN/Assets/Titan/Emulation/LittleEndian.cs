using System;

namespace Titan.Emulation
{
    /// <summary>Writes little-endian values into an existing buffer without allocating.</summary>
    internal struct LittleEndianWriter
    {
        private readonly byte[] _buffer;

        public LittleEndianWriter(byte[] buffer, int position)
        {
            _buffer = buffer;
            Position = position;
        }

        public int Position { get; private set; }

        public void Write(byte value) => _buffer[Position++] = value;

        public void Write(ushort value)
        {
            Write((byte)value);
            Write((byte)(value >> 8));
        }

        public void Write(uint value)
        {
            Write((ushort)value);
            Write((ushort)(value >> 16));
        }

        public void Write(ulong value)
        {
            Write((uint)value);
            Write((uint)(value >> 32));
        }

        public void Write(float value) => Write((uint)BitConverter.SingleToInt32Bits(value));

        public void Write(double value) => Write((ulong)BitConverter.DoubleToInt64Bits(value));
    }

    /// <summary>Reads little-endian values from a buffer without allocating.</summary>
    internal struct LittleEndianReader
    {
        private readonly byte[] _buffer;

        public LittleEndianReader(byte[] buffer, int position)
        {
            _buffer = buffer;
            Position = position;
        }

        public int Position { get; private set; }

        public byte ReadByte() => _buffer[Position++];

        public ushort ReadUInt16()
        {
            byte low = ReadByte();
            return (ushort)(low | (ReadByte() << 8));
        }

        public uint ReadUInt32()
        {
            ushort low = ReadUInt16();
            return low | ((uint)ReadUInt16() << 16);
        }

        public ulong ReadUInt64()
        {
            uint low = ReadUInt32();
            return low | ((ulong)ReadUInt32() << 32);
        }

        public float ReadSingle() => BitConverter.Int32BitsToSingle((int)ReadUInt32());

        public double ReadDouble() => BitConverter.Int64BitsToDouble((long)ReadUInt64());
    }
}
