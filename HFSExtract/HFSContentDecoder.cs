using System;
using System.IO;

namespace HFSExtract {
    /// <summary>
    /// Removes the extra content layer some game files (e.g. sqlite/heroes.db3) carry inside the HFS payload:
    /// one marker byte, then the original file XORed with a repeating 4096-byte key.
    /// </summary>
    public static class HFSContentDecoder {
        public const int KeySize = 4096;

        // The marker byte appears to select the key. Only the key for 0x6f is known.
        private const byte KnownMarker = 0x6f;
        private static readonly Lazy<byte[]> Key = new(LoadKey);

        private static ReadOnlySpan<byte> SqliteSignature => "SQLite format 3\0"u8;
        private static ReadOnlySpan<byte> Utf16Signature => new byte[] { 0xff, 0xfe };

        /// <summary>
        /// Decodes <paramref name="data"/> if it has a known marker and decodes to the signature expected for the
        /// path's extension. Otherwise returns false and the data should be used unchanged.
        /// </summary>
        public static bool TryDecode(string path, ReadOnlyMemory<byte> data, out ReadOnlyMemory<byte> decoded) {
            ArgumentNullException.ThrowIfNull(path);
            decoded = data;
            ReadOnlySpan<byte> signature;
            if (path.EndsWith(".db3", StringComparison.OrdinalIgnoreCase)) signature = SqliteSignature;
            else if (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) signature = Utf16Signature;
            else return false;

            var source = data.Span;
            if (source.Length < signature.Length + 1 || source[0] != KnownMarker) return false;
            source = source[1..];
            var key = Key.Value;
            for (var i = 0; i < signature.Length; i++) {
                if ((source[i] ^ key[i]) != signature[i]) return false;
            }

            var result = new byte[source.Length];
            for (var i = 0; i < result.Length; i++) result[i] = (byte)(source[i] ^ key[i % KeySize]);
            decoded = result;
            return true;
        }

        private static byte[] LoadKey() {
            using var stream = typeof(HFSContentDecoder).Assembly.GetManifestResourceStream("HFSExtract.Keys.content-6f.bin")
                ?? throw new InvalidOperationException("Embedded content key is missing.");
            var key = new byte[KeySize];
            stream.ReadExactly(key);
            return key;
        }
    }
}
