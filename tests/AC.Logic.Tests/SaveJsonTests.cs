using System.IO;
using System.IO.Compression;
using System.Text;
using AC.Logic;
using Newtonsoft.Json.Linq;
using Xunit;

public class SaveJsonTests
{
    private static string Zip(string json)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            zlib.Write(bytes, 0, bytes.Length);
        }
        return System.Convert.ToBase64String(output.ToArray());
    }

    [Fact]
    public void Expand_DecodesNestedPayloads()
    {
        string inner = Zip("{\"Cash\":5}");
        string outer = Zip("{\"Blocks\":[{\"Key\":\"Inventory\",\"SerializedData\":\"" + inner + "\"}]}");
        var root = JObject.Parse("{\"balance.earth|0\":\"" + outer + "\"}");

        var expanded = SaveJson.Expand(root);

        Assert.Equal(5, (int)expanded["balance.earth|0"]!["Blocks"]![0]!["SerializedData"]!["Cash"]!);
    }

    [Fact]
    public void Expand_KeepsPlainStrings()
    {
        var root = JObject.Parse("{\"a\":\"hello\",\"b\":3}");
        var expanded = SaveJson.Expand(root);
        Assert.Equal("hello", (string)expanded["a"]!);
        Assert.Equal(3, (int)expanded["b"]!);
    }

    [Fact]
    public void Expand_DecodedNonJsonStaysAString()
    {
        var root = new JObject { ["a"] = Zip("not json at all") };
        var expanded = SaveJson.Expand(root);
        Assert.Equal("not json at all", (string)expanded["a"]!);
    }

    [Fact]
    public void Redact_RemovesSensitivePropertiesAndNamesThem()
    {
        var root = JObject.Parse("{\"cash\":1,\"PlayFabId\":\"X\",\"inner\":{\"sessionTicket\":\"Y\",\"owned\":2}}");
        var removed = SaveJson.Redact(root);
        Assert.Equal(new[] { "PlayFabId", "inner.sessionTicket" }, removed);
        Assert.Null(root["PlayFabId"]);
        Assert.Null(root["inner"]!["sessionTicket"]);
        Assert.Equal(1, (int)root["cash"]!);
        Assert.Equal(2, (int)root["inner"]!["owned"]!);
    }

    [Fact]
    public void Redact_SensitiveBlockKey_DropsBlockDataKeepsKey()
    {
        var root = JObject.Parse("{\"Blocks\":[{\"Key\":\"Stats\",\"SerializedData\":{\"n\":1}},{\"Key\":\"RegisteredPlayfabIDs\",\"Version\":1,\"SerializedData\":{\"Id\":\"F1\"}}]}");
        var removed = SaveJson.Redact(root);
        var blocks = (JArray)root["Blocks"]!;
        Assert.Equal(1, (int)blocks[0]!["SerializedData"]!["n"]!);
        Assert.Equal("RegisteredPlayfabIDs", (string)blocks[1]!["Key"]!);
        Assert.True((bool)blocks[1]!["Redacted"]!);
        Assert.Null(blocks[1]!["SerializedData"]);
        Assert.Null(blocks[1]!["Version"]);
        Assert.Equal(new[] { "Blocks[1](RegisteredPlayfabIDs)" }, removed);
    }

    [Fact]
    public void Redact_RecursesIntoArrays()
    {
        var root = JObject.Parse("{\"list\":[{\"email\":\"a@b\"},{\"ok\":1}]}");
        var removed = SaveJson.Redact(root);
        Assert.Equal(new[] { "list[0].email" }, removed);
        Assert.Null(root["list"]![0]!["email"]);
    }

    [Fact]
    public void Redact_NonStringKeyIsNotABlock()
    {
        var root = JObject.Parse("{\"Key\":5,\"n\":1}");
        Assert.Empty(SaveJson.Redact(root));
        Assert.Equal(1, (int)root["n"]!);
    }

    [Fact]
    public void Redact_NothingSensitive_RemovesNothing()
    {
        var root = JObject.Parse("{\"Key\":\"Stats\",\"sessionCount\":4}");
        Assert.Empty(SaveJson.Redact(root));
        Assert.Equal(4, (int)root["sessionCount"]!);
    }
}
