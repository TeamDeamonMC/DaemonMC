using fNbt;

namespace DaemonMC
{
    public class ToDataTypes
    {
        public static void HexDump(byte[] buffer, int lenght)
        {
            for (int i = 0; i < lenght; i++)
            {
                Console.Write(buffer[i].ToString("X2") + " ");
                if ((i + 1) % 16 == 0)
                {
                    Console.WriteLine();
                }
            }
            Console.WriteLine();
        }

        public static byte[] GetByteSum(byte[] byte1, byte[] byte2)
        {
            var result = new byte[byte1.Length + byte2.Length];
            Buffer.BlockCopy(byte1, 0, result, 0, byte1.Length);
            Buffer.BlockCopy(byte2, 0, result, byte1.Length, byte2.Length);
            return result;
        }

        public static byte[] WriteVarint(int value)
        {
            List<byte> bytes = new List<byte>();
            while ((value & -128) != 0)
            {
                bytes.Add((byte)((value & 127) | 128));
                value >>= 7;
            }
            bytes.Add((byte)(value & 127));
            return bytes.ToArray();
        }

        public static int ReadVarInt(byte[] buffer)
        {
            int value = 0;
            int size = 0;

            while (true)
            {
                byte currentByte = buffer[size];
                value |= (currentByte & 0x7F) << (size * 7);

                if ((currentByte & 0x80) == 0)
                {
                    break;
                }

                size++;
            }

            return value;
        }

        public static uint ReadUInt32(Stream stream)
        {
            using (BinaryReader reader = new BinaryReader(stream, System.Text.Encoding.Default, true))
            {
                return reader.ReadUInt32();
            }
        }

        public static void WriteUInt32(Stream stream, uint value)
        {
            using (BinaryWriter writer = new BinaryWriter(stream, System.Text.Encoding.Default, true))
            {
                writer.Write(value);
            }
        }

        public static NbtCompound Base64ToNbt(string base64, bool littleEdian, bool varInt)
        {
            base64 = base64.Replace("\\/", "/");

            byte[] bytes = Convert.FromBase64String(base64);

            var file = new NbtFile
            {
                BigEndian = !littleEdian,
                UseVarInt = varInt,
            };

            file.LoadFromBuffer(bytes, 0, bytes.Length, NbtCompression.None);
            return file.RootTag;
        }

        public static uint ToArgb(uint abgr) => (abgr & 0xFF00FF00) | ((abgr & 0xFF) << 16) | ((abgr >> 16) & 0xFF);
    }
}
