using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace AC.Logic
{
    /// <summary>
    /// The game stores save blocks as base64 of zlib-compressed UTF-8 JSON (at max compression they start with "eNq").
    /// </summary>
    public static class PayloadCodec
    {
        /// <summary>Decodes a base64 zlib payload. Returns false (and null) for anything else.</summary>
        public static bool TryDecode(string? value, out string? decoded)
        {
            decoded = null;
            if (string.IsNullOrEmpty(value))
                return false;
            try
            {
                byte[] bytes = Convert.FromBase64String(value);
                if (!HasZlibHeader(bytes))
                    return false;
                // zlib = 2-byte header + raw deflate + 4-byte Adler-32; DeflateStream reads the raw part.
                using var input = new MemoryStream(bytes, 2, bytes.Length - 2);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                using var reader = new StreamReader(deflate, Encoding.UTF8);
                decoded = reader.ReadToEnd();
                return true;
            }
            catch (Exception e) when (e is FormatException || e is InvalidDataException || e is ArgumentException)
            {
                return false;
            }
        }

        /// <summary>RFC 1950: CMF 0x78 (deflate, 32K window) and (CMF*256 + FLG) divisible by 31.</summary>
        private static bool HasZlibHeader(byte[] bytes) =>
            bytes.Length > 2 && bytes[0] == 0x78 && ((bytes[0] << 8) | bytes[1]) % 31 == 0;
    }
}
