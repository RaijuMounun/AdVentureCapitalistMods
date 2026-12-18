using System.IO;
using System.IO.Compression;
using System.Text;
using AC.Logic;
using Xunit;

public class PayloadCodecTests
{
    private static string Encode(string json, CompressionLevel level = CompressionLevel.SmallestSize)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, level, leaveOpen: true))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            zlib.Write(bytes, 0, bytes.Length);
        }
        return System.Convert.ToBase64String(output.ToArray());
    }

    [Fact]
    public void RoundTrip()
    {
        string encoded = Encode("{\"Version\":6,\"Name\":\"çğü\"}");
        Assert.StartsWith("eNq", encoded);
        Assert.True(PayloadCodec.TryDecode(encoded, out var decoded));
        Assert.Equal("{\"Version\":6,\"Name\":\"çğü\"}", decoded);
    }

    [Fact]
    public void RealGamePrefix_Decodes()
    {
        // A real block from the game: CashLeaderboardScoreProviderSaveData.
        const string block = "eNqrVgrJL0nMcU0sysvMSy/2TcwrySwuTlSyMtAz0EGVc60oyM9LzSsByukoeRYHJ+cXpYYWhOS7JJakKlmVFJWm1gIAVP8cDg==";
        Assert.True(PayloadCodec.TryDecode(block, out var decoded));
        Assert.Contains("TotalEarningsMantissa", decoded);
    }

    [Fact]
    public void DefaultCompression_AlsoDecodes()
    {
        string encoded = Encode("[1,2,3]", CompressionLevel.Optimal);
        Assert.True(PayloadCodec.TryDecode(encoded, out var decoded));
        Assert.Equal("[1,2,3]", decoded);
    }

    [Fact]
    public void WrongCompressionMethodByte_ReturnsFalse()
    {
        // Same payload with CMF changed from 0x78 to 0x79.
        byte[] bytes = System.Convert.FromBase64String(Encode("[1]"));
        bytes[0] = 0x79;
        Assert.False(PayloadCodec.TryDecode(System.Convert.ToBase64String(bytes), out _));
    }

    [Fact]
    public void BadHeaderCheck_ReturnsFalse()
    {
        // CMF stays 0x78 but FLG no longer makes the header a multiple of 31.
        byte[] bytes = System.Convert.FromBase64String(Encode("[1]"));
        bytes[1] = (byte)(bytes[1] + 1);
        Assert.False(PayloadCodec.TryDecode(System.Convert.ToBase64String(bytes), out _));
    }

    [Fact]
    public void HeaderOnly_ReturnsFalse() => Assert.False(PayloadCodec.TryDecode(System.Convert.ToBase64String(new byte[] { 0x78, 0xDA }), out _));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("{\"a\":1}")]
    public void NotAPayload_ReturnsFalse(string? value)
    {
        Assert.False(PayloadCodec.TryDecode(value, out var decoded));
        Assert.Null(decoded);
    }

    [Fact]
    public void BrokenBase64_ReturnsFalse()
    {
        Assert.False(PayloadCodec.TryDecode("eNq!!!", out var decoded));
        Assert.Null(decoded);
    }

    [Fact]
    public void ZlibHeaderButBrokenDeflate_ReturnsFalse()
    {
        // Valid zlib header (78 DA) followed by bytes that are not a deflate stream (reserved block type 3).
        string value = System.Convert.ToBase64String(new byte[] { 0x78, 0xDA, 0xFF, 0xFF, 0xFF, 0xFF });
        Assert.False(PayloadCodec.TryDecode(value, out var decoded));
        Assert.Null(decoded);
    }
}
