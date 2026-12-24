using System;
using System.Collections.Generic;

namespace Titan.Emulation.Serial
{
    /// <summary>
    /// One direction of an asynchronous serial line. Bytes come out no faster than the baud rate allows. Renode moves UART
    /// bytes in zero time, so without this the link would look about a hundred times faster than the real one.
    /// </summary>
    public sealed class SerialLine
    {
        /// <summary>8N1: one start bit, eight data bits, one stop bit.</summary>
        private const double BitsPerByte = 10.0;

        private readonly Queue<byte> _bytes;
        private readonly double _bytesPerSecond;
        private double _credit;

        public SerialLine(int baudRate, int capacity)
        {
            _bytesPerSecond = baudRate / BitsPerByte;
            _bytes = new Queue<byte>(capacity);
        }

        public int Pending => _bytes.Count;

        public void Clear()
        {
            _bytes.Clear();
            _credit = 0.0;
        }

        public void Enqueue(byte[] source, int offset, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _bytes.Enqueue(source[offset + i]);
            }
        }

        /// <summary>Moves the bytes that finish within the next <paramref name="deltaTime"/> seconds to the destination.</summary>
        public int Transfer(double deltaTime, byte[] destination, int offset)
        {
            if (_bytes.Count == 0)
            {
                // An idle line does not save up time.
                _credit = 0.0;
                return 0;
            }

            _credit += _bytesPerSecond * deltaTime;
            int count = Math.Min((int)_credit, Math.Min(_bytes.Count, destination.Length - offset));
            for (int i = 0; i < count; i++)
            {
                destination[offset + i] = _bytes.Dequeue();
            }

            _credit -= count;
            return count;
        }
    }
}
