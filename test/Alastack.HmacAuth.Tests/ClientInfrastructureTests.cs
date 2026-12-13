namespace Alastack.HmacAuth.Tests;

public class ClientInfrastructureTests
{
    [Fact]
    public void NonceGenerator_ProducesLowercaseHexGuid()
    {
        var nonce = new NonceGenerator().Generate("id1");

        Assert.Equal(32, nonce.Length);
        Assert.Matches("^[0-9a-f]{32}$", nonce);
    }

    [Fact]
    public void NonceGenerator_ProducesUniqueValuesForTheSameId()
    {
        var generator = new NonceGenerator();

        var values = Enumerable.Range(0, 100).Select(_ => generator.Generate("id1")).ToArray();

        Assert.Equal(values.Length, values.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TimestampCalculator_ReturnsUnixSecondsWithOffset()
    {
        var calculator = new TimestampCalculator();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var withoutOffset = calculator.Calculate(0);
        var withOffset = calculator.Calculate(120);

        Assert.InRange(withoutOffset, now - 2, now + 2);
        Assert.InRange(withOffset - withoutOffset, 119, 121);
    }

    [Fact]
    public void AuthenticationHeader_DefaultHeaderName_IsGeneric()
    {
        var header = new AuthenticationHeader { Scheme = "Hmac", Parameter = "value" };

        Assert.Equal("Authorization", header.HeaderName);
        Assert.True(header.IsGenericHeaderName);
        Assert.Equal("Hmac", header.Scheme);
        Assert.Equal("value", header.Parameter);
    }

    [Fact]
    public void AuthenticationHeader_CustomHeaderName_IsNotGeneric()
    {
        var header = new AuthenticationHeader { HeaderName = "X-Authorization" };

        Assert.False(header.IsGenericHeaderName);
    }

    [Fact]
    public void AuthenticationHeader_Properties_AreMutable()
    {
        var header = new AuthenticationHeader();

        header.Properties["custom"] = 42;

        Assert.Equal(42, header.Properties["custom"]);
    }
}
