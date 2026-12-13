using Alastack.HmacAuth;

namespace Alastack.HmacAuth.Tests;

public class ParameterParsingTests
{
    [Fact]
    public void HmacExtractor_ValidHeader_ExtractsSixParameters()
    {
        var parameters = new HmacParameterExtractor().Extract("Hmac id123:1662118565:nonce:sig:");

        Assert.Equal(6, parameters.Count);
        Assert.Equal("Hmac", parameters["scheme"]);
        Assert.Equal("id123", parameters["appId"]);
        Assert.Equal("1662118565", parameters["timestamp"]);
        Assert.Equal("nonce", parameters["nonce"]);
        Assert.Equal("sig", parameters["signature"]);
        Assert.Equal(String.Empty, parameters["payloadHash"]);
    }

    [Theory]
    [InlineData("Hmac id123:1662118565:nonce:sig")]
    [InlineData("Hmacid123:1662118565:nonce:sig:")]
    [InlineData("")]
    public void HmacExtractor_MalformedHeader_ReturnsEmpty(string header)
    {
        Assert.Empty(new HmacParameterExtractor().Extract(header));
    }

    [Fact]
    public void HmacParameters_ValidHeader_Parses()
    {
        var parameters = new HmacParameterExtractor().Extract("Hmac id123:1662118565:nonce:sig:");

        var parsed = HmacParameters.Parse(parameters);

        Assert.Equal("id123", parsed.AppId);
        Assert.Equal(1662118565, parsed.Timestamp);
        Assert.Equal("nonce", parsed.Nonce);
        Assert.Equal("sig", parsed.Signature);
        Assert.Equal(String.Empty, parsed.PayloadHash);
    }

    [Fact]
    public void HmacParameters_MissingKey_Throws()
    {
        var parameters = new Dictionary<string, string> { ["appId"] = "id123" };

        Assert.Throws<KeyNotFoundException>(() => HmacParameters.Parse(parameters));
    }

    [Fact]
    public void HmacParameters_NonNumericTimestamp_Throws()
    {
        var parameters = new HmacParameterExtractor().Extract("Hmac id123:not-a-number:nonce:sig:");

        Assert.Throws<FormatException>(() => HmacParameters.Parse(parameters));
    }

    [Fact]
    public void HawkExtractor_ValidHeader_ExtractsParameters()
    {
        var parameters = new HawkParameterExtractor().Extract("Hawk id=\"id1\", ts=\"1662118565\", nonce=\"n1\", mac=\"m1\"");

        Assert.Equal("Hawk", parameters["scheme"]);
        Assert.Equal("id1", parameters["id"]);
        Assert.Equal("1662118565", parameters["ts"]);
        Assert.Equal("n1", parameters["nonce"]);
        Assert.Equal("m1", parameters["mac"]);
    }

    [Fact]
    public void HawkExtractor_MissingSpace_ReturnsEmptyWithoutThrowing()
    {
        Assert.Empty(new HawkParameterExtractor().Extract("Hawk"));
    }
}
