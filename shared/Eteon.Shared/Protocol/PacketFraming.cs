using System;
using System.IO;

namespace Eteon.Shared.Protocol
{
    /// <summary>
    /// Кадрирование пакетов поверх TCP-потока:
    /// [ushort длина][byte PacketId][полезная нагрузка].
    /// Длина покрывает PacketId + нагрузку, максимум 64 КиБ на пакет.
    /// </summary>
    public static class PacketFraming
    {
        public const int MaxPacketSize = ushort.MaxValue;
        public const int HeaderSize = 2;

        /// <summary>Собирает готовый к отправке кадр в byte[].</summary>
        public static byte[] Build(PacketId id, Action<BinaryWriter> writePayload = null)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                // Заглушка под длину, заполняется после записи нагрузки.
                w.Write((ushort)0);
                w.Write((byte)id);
                writePayload?.Invoke(w);
                w.Flush();

                var buf = ms.ToArray();
                int bodyLength = buf.Length - HeaderSize;
                if (bodyLength > MaxPacketSize)
                    throw new InvalidOperationException($"Packet {id} exceeds {MaxPacketSize} bytes.");

                buf[0] = (byte)(bodyLength & 0xFF);
                buf[1] = (byte)((bodyLength >> 8) & 0xFF);
                return buf;
            }
        }

        /// <summary>
        /// Блокирующе читает один кадр из потока. Возвращает false при закрытии соединения.
        /// </summary>
        public static bool TryRead(Stream stream, out PacketId id, out byte[] payload)
        {
            id = default;
            payload = null;

            var header = new byte[HeaderSize];
            if (!ReadExact(stream, header, HeaderSize))
                return false;

            int bodyLength = header[0] | (header[1] << 8);
            if (bodyLength < 1)
                return false;

            var body = new byte[bodyLength];
            if (!ReadExact(stream, body, bodyLength))
                return false;

            id = (PacketId)body[0];
            payload = new byte[bodyLength - 1];
            Array.Copy(body, 1, payload, 0, payload.Length);
            return true;
        }

        private static bool ReadExact(Stream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    return false;
                offset += read;
            }
            return true;
        }
    }
}
