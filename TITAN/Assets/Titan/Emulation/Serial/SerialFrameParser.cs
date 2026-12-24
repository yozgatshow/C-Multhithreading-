namespace Titan.Emulation.Serial
{
    /// <summary>
    /// Finds complete frames in a byte stream. Damaged frames are counted and skipped; the search for the next start byte
    /// resumes with the byte after them.
    /// </summary>
    public sealed class SerialFrameParser
    {
        private enum State
        {
            Start,
            Length,
            Type,
            Payload,
            CrcLow,
            CrcHigh,
        }

        private State _state;
        private int _index;
        private ushort _crc;
        private byte _receivedCrcLow;

        /// <summary>Type of the frame completed by the last successful <see cref="Push"/>.</summary>
        public McuFrameType Type { get; private set; }

        public int Length { get; private set; }

        /// <summary>Only the first <see cref="Length"/> bytes belong to the current frame.</summary>
        public byte[] Payload { get; } = new byte[McuProtocol.MaxPayload];

        public int RejectedFrames { get; private set; }

        public void Reset()
        {
            _state = State.Start;
            RejectedFrames = 0;
        }

        /// <summary>Returns true when this byte completes a valid frame.</summary>
        public bool Push(byte value)
        {
            switch (_state)
            {
                case State.Start:
                    if (value == McuProtocol.StartByte)
                    {
                        _state = State.Length;
                    }

                    return false;

                case State.Length:
                    if (value > McuProtocol.MaxPayload)
                    {
                        RejectedFrames++;
                        _state = State.Start;
                        return false;
                    }

                    Length = value;
                    _crc = McuProtocol.UpdateCrc(0xFFFF, value);
                    _state = State.Type;
                    return false;

                case State.Type:
                    Type = (McuFrameType)value;
                    _crc = McuProtocol.UpdateCrc(_crc, value);
                    _index = 0;
                    _state = Length > 0 ? State.Payload : State.CrcLow;
                    return false;

                case State.Payload:
                    Payload[_index++] = value;
                    _crc = McuProtocol.UpdateCrc(_crc, value);
                    if (_index == Length)
                    {
                        _state = State.CrcLow;
                    }

                    return false;

                case State.CrcLow:
                    _receivedCrcLow = value;
                    _state = State.CrcHigh;
                    return false;

                default:
                    _state = State.Start;
                    if ((_receivedCrcLow | (value << 8)) == _crc)
                    {
                        return true;
                    }

                    RejectedFrames++;
                    return false;
            }
        }
    }
}
