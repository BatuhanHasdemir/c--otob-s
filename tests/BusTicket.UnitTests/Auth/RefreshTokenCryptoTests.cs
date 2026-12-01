using BusTicket.Application.Auth;

namespace BusTicket.UnitTests.Auth;

public sealed class RefreshTokenCryptoTests
{
    [Fact]
    public void Generated_token_is_base64url_of_32_bytes()
    {
        var (token, _) = RefreshTokenCrypto.Generate();

        Assert.Equal(RefreshTokenCrypto.TokenLength, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
    }

    [Fact]
    public void Generated_tokens_are_unique()
    {
        var tokens = Enumerable.Range(0, 1000).Select(_ => RefreshTokenCrypto.Generate().Token).ToHashSet();

        Assert.Equal(1000, tokens.Count);
    }

    [Fact]
    public void Hash_is_deterministic_sha256_hex_and_differs_from_the_token()
    {
        var (token, hash) = RefreshTokenCrypto.Generate();

        Assert.Equal(hash, RefreshTokenCrypto.Hash(token));
        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9A-F]+$", hash);
        Assert.NotEqual(token, hash);
    }

    [Fact]
    public void Known_value_hashes_as_expected()
    {
        // SHA-256("abc")
        Assert.Equal(
            "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
            RefreshTokenCrypto.Hash("abc"));
    }
}
