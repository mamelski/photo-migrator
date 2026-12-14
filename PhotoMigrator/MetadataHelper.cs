using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PhotoMigrator;

public static class MetadataHelper
{
    private static readonly DateTime MacEpochUtc = new(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly string[] ExifFormats =
    [
        "yyyy:MM:dd HH:mm:ss", "yyyy/MM/dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss",
        "yyyy:MM:dd HH:mm:ss zzz", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:sszzz"
    ];

    public static DateTime GetOriginalDate(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();

        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            DateTime? parsedDate = null;
            if (ext is ".jpg" or ".jpeg" or ".png" or ".tiff" or ".tif")
            {
                parsedDate = ExtractExifDate(stream);
            }
            else if (ext is ".mov" or ".mp4" or ".m4v" or ".heic" or ".heif")
            {
                parsedDate = ExtractQuickTimeOrHeicDate(stream);
            }

            if (parsedDate.HasValue && parsedDate.Value.Year >= 1990 && parsedDate.Value <= DateTime.Now.AddDays(2))
            {
                return parsedDate.Value;
            }
        }
        catch
        {
            // Ignoruj błędy odczytu strumienia
        }

        // 1. Fallback: Wzorzec daty w nazwie pliku (np. IMG_20240512_142211, 2024-05-12)
        var nameDate = ExtractDateFromFileName(Path.GetFileNameWithoutExtension(filePath));
        if (nameDate.HasValue) return nameDate.Value;

        // 2. Fallback: Data utworzenia lub modyfikacji pliku w systemie
        try
        {
            var creation = File.GetCreationTime(filePath);
            var write = File.GetLastWriteTime(filePath);
            return creation < write && creation.Year >= 1990 ? creation : write;
        }
        catch
        {
            return DateTime.Now;
        }
    }

    public static bool AreFilesIdentical(string path1, string path2)
    {
        var fi1 = new FileInfo(path1);
        var fi2 = new FileInfo(path2);
        if (fi1.Length != fi2.Length) return false;

        return GetSha256(path1) == GetSha256(path2);
    }

    public static string GetSha256(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        byte[] hash = sha256.ComputeHash(stream);
        return Convert.ToHexString(hash);
    }

    private static DateTime? ExtractExifDate(Stream stream)
    {
        var buffer = new byte[4];
        if (stream.Read(buffer, 0, 2) != 2 || buffer[0] != 0xFF || buffer[1] != 0xD8) return null;

        while (stream.Position < stream.Length)
        {
            if (stream.ReadByte() != 0xFF) break;
            int marker = stream.ReadByte();
            if (marker is -1 or 0xDA or 0xD9) break;

            if (stream.Read(buffer, 0, 2) != 2) break;
            int length = BinaryPrimitives.ReadUInt16BigEndian(buffer) - 2;
            if (length <= 0) break;

            if (marker == 0xE1 && length > 6) // APP1 Exif
            {
                var app1 = new byte[length];
                if (stream.Read(app1, 0, length) == length &&
                    app1[0] == (byte)'E' && app1[1] == (byte)'x' && app1[2] == (byte)'i' && app1[3] == (byte)'f' &&
                    app1[4] == 0 && app1[5] == 0)
                {
                    return ParseTiffDate(app1.AsSpan(6));
                }
            }
            else
            {
                stream.Seek(length, SeekOrigin.Current);
            }
        }
        return null;
    }

    private static DateTime? ExtractQuickTimeOrHeicDate(Stream stream)
    {
        // 1. Sprawdź atomy ISO BMFF / QuickTime (mvhd creation_time)
        stream.Seek(0, SeekOrigin.Begin);
        var date = ScanIsoBoxes(stream, 0, stream.Length);
        if (date.HasValue) return date.Value;

        // 2. Dla HEIC: wyszukaj osadzony blok Exif
        stream.Seek(0, SeekOrigin.Begin);
        int maxSearch = (int)Math.Min(stream.Length, 2 * 1024 * 1024);
        var searchBuf = new byte[maxSearch];
        int read = stream.Read(searchBuf, 0, maxSearch);
        var span = searchBuf.AsSpan(0, read);

        byte[] exifPattern = [(byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0];
        int idx = span.IndexOf(exifPattern);
        if (idx >= 0 && idx + 6 < span.Length)
        {
            var exifDate = ParseTiffDate(span[(idx + 6)..]);
            if (exifDate.HasValue) return exifDate.Value;
        }

        return null;
    }

    private static DateTime? ScanIsoBoxes(Stream stream, long start, long end)
    {
        stream.Seek(start, SeekOrigin.Begin);
        var header = new byte[8];

        while (stream.Position < end)
        {
            long boxStart = stream.Position;
            if (stream.Read(header, 0, 8) != 8) break;

            uint size32 = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, 4));
            string type = Encoding.ASCII.GetString(header, 4, 4);

            long boxSize = size32 == 1 ? ReadInt64(stream) : (size32 == 0 ? end - boxStart : size32);
            int headerSize = size32 == 1 ? 16 : 8;
            if (boxSize < headerSize) break;

            long boxEnd = Math.Min(boxStart + boxSize, end);
            long payloadStart = boxStart + headerSize;

            if (type is "moov" or "trak" or "mdia" or "udta" or "meta")
            {
                var sub = ScanIsoBoxes(stream, payloadStart, boxEnd);
                if (sub.HasValue) return sub;
            }
            else if (type == "mvhd" || type == "mdhd")
            {
                stream.Seek(payloadStart, SeekOrigin.Begin);
                int version = stream.ReadByte();
                if (version == 0)
                {
                    stream.Seek(3, SeekOrigin.Current); // flags
                    var buf = new byte[4];
                    if (stream.Read(buf, 0, 4) == 4)
                    {
                        uint seconds = BinaryPrimitives.ReadUInt32BigEndian(buf);
                        if (seconds > 0)
                        {
                            var dt = MacEpochUtc.AddSeconds(seconds).ToLocalTime();
                            if (dt.Year >= 1990 && dt <= DateTime.Now.AddDays(2)) return dt;
                        }
                    }
                }
            }

            stream.Seek(boxEnd, SeekOrigin.Begin);
        }
        return null;
    }

    private static long ReadInt64(Stream stream)
    {
        var buf = new byte[8];
        return stream.Read(buf, 0, 8) == 8 ? (long)BinaryPrimitives.ReadUInt64BigEndian(buf) : 0;
    }

    private static DateTime? ParseTiffDate(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8) return null;
        bool isLittleEndian = data[0] == 'I' && data[1] == 'I';
        if (!isLittleEndian && !(data[0] == 'M' && data[1] == 'M')) return null;

        ushort magic = isLittleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data[2..4]) : BinaryPrimitives.ReadUInt16BigEndian(data[2..4]);
        if (magic != 42) return null;

        uint ifdOffset = isLittleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(data[4..8]) : BinaryPrimitives.ReadUInt32BigEndian(data[4..8]);
        return ParseIfd(data, ifdOffset, isLittleEndian, depth: 0);
    }

    private static DateTime? ParseIfd(ReadOnlySpan<byte> data, uint offset, bool le, int depth)
    {
        if (depth > 4 || offset + 2 > data.Length) return null;
        ushort count = le ? BinaryPrimitives.ReadUInt16LittleEndian(data.Slice((int)offset, 2)) : BinaryPrimitives.ReadUInt16BigEndian(data.Slice((int)offset, 2));

        int cur = (int)offset + 2;
        uint exifSubIfdOffset = 0;

        for (int i = 0; i < count && cur + 12 <= data.Length; i++, cur += 12)
        {
            ushort tag = le ? BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(cur, 2)) : BinaryPrimitives.ReadUInt16BigEndian(data.Slice(cur, 2));
            uint valOffset = le ? BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(cur + 8, 4)) : BinaryPrimitives.ReadUInt32BigEndian(data.Slice(cur + 8, 4));

            if (tag == 0x8769) exifSubIfdOffset = valOffset;
            else if (tag is 0x9003 or 0x9004 or 0x0132) // DateTimeOriginal, DateTimeDigitized, DateTime
            {
                if (valOffset + 19 <= data.Length)
                {
                    string dateStr = Encoding.ASCII.GetString(data.Slice((int)valOffset, 19));
                    if (DateTime.TryParseExact(dateStr, ExifFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                        return dt;
                }
            }
        }

        if (exifSubIfdOffset > 0)
        {
            var subDate = ParseIfd(data, exifSubIfdOffset, le, depth + 1);
            if (subDate.HasValue) return subDate;
        }

        return null;
    }

    private static DateTime? ExtractDateFromFileName(string fileName)
    {
        var match = Regex.Match(fileName, @"(?:IMG_|VID_|WP_)?(20\d{2})[-_]?(\d{2})[-_]?(\d{2})");
        if (match.Success &&
            int.TryParse(match.Groups[1].Value, out int y) &&
            int.TryParse(match.Groups[2].Value, out int m) &&
            int.TryParse(match.Groups[3].Value, out int d) &&
            m is >= 1 and <= 12 && d is >= 1 and <= 31)
        {
            return new DateTime(y, m, d);
        }
        return null;
    }
}
