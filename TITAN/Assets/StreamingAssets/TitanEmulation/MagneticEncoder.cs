using System;
using Antmicro.Renode.Core;
using Antmicro.Renode.Logging;
using Antmicro.Renode.Peripherals.SPI;

namespace Antmicro.Renode.Peripherals.Titan
{
    /// <summary>
    /// AS5047 class 14-bit absolute encoder on SPI. Frames are 16 bits between two chip-select edges, carry even parity,
    /// and the answer to a read command is shifted out during the following frame.
    /// </summary>
    public sealed class MagneticEncoder : ISPIPeripheral, IGPIOReceiver
    {
        private const ushort ReadFlag = 0x4000;
        private const ushort ErrorFlag = 0x4000;
        private const ushort AddressMask = 0x3FFF;
        private const int CountsPerTurn = 1 << 14;

        private ushort response;
        private ushort shiftRegister;
        private int receivedBytes;
        private bool selected;
        private bool frameError;

        /// <summary>Shaft angle at the moment of the call, rad.</summary>
        public Func<double> ShaftAngle { get; set; } = () => 0.0;

        public void Reset()
        {
            response = 0;
            shiftRegister = 0;
            receivedBytes = 0;
            frameError = false;
        }

        /// <summary>Chip select, active low.</summary>
        public void OnGPIO(int number, bool value)
        {
            if(value == !selected)
            {
                return;
            }
            selected = !value;
            if(selected)
            {
                receivedBytes = 0;
                shiftRegister = 0;
            }
            else
            {
                FinishFrame();
            }
        }

        public byte Transmit(byte data)
        {
            if(!selected)
            {
                this.Log(LogLevel.Warning, "SPI transfer while the encoder is not selected.");
                return 0xFF;
            }
            var answer = receivedBytes == 0 ? (byte)(response >> 8) : (byte)response;
            shiftRegister = (ushort)((shiftRegister << 8) | data);
            receivedBytes++;
            return answer;
        }

        public void FinishTransmission()
        {
            // The frame ends with the chip-select edge, not with the SPI peripheral.
        }

        private void FinishFrame()
        {
            if(receivedBytes == 0)
            {
                return;
            }
            if(receivedBytes != 2 || HasOddOnes(shiftRegister) || (shiftRegister & ReadFlag) == 0)
            {
                this.Log(LogLevel.Warning, "Invalid encoder frame: {0} bytes, 0x{1:X4}.", receivedBytes, shiftRegister);
                frameError = true;
                response = WithParity(ErrorFlag);
                return;
            }

            switch(shiftRegister & AddressMask)
            {
            case 0x0000: // NOP
                response = 0;
                break;
            case 0x0001: // ERRFL, cleared by reading
                response = WithParity((ushort)(frameError ? 1 : 0));
                frameError = false;
                break;
            case 0x3FFE: // ANGLEUNC
            case 0x3FFF: // ANGLECOM
                response = WithParity(EncodeAngle(ShaftAngle()));
                break;
            default:
                this.Log(LogLevel.Warning, "Read of unmodelled encoder register 0x{0:X4}.", shiftRegister & AddressMask);
                response = 0;
                break;
            }
        }

        private static ushort EncodeAngle(double angle)
        {
            var turns = angle / (2.0 * Math.PI);
            var fraction = turns - Math.Floor(turns);
            return (ushort)((int)Math.Floor(fraction * CountsPerTurn + 0.5) & AddressMask);
        }

        private static ushort WithParity(ushort value)
        {
            return HasOddOnes(value) ? (ushort)(value | 0x8000) : value;
        }

        private static bool HasOddOnes(ushort value)
        {
            var bits = 0;
            for(; value != 0; value &= (ushort)(value - 1))
            {
                bits++;
            }
            return bits % 2 != 0;
        }
    }
}
