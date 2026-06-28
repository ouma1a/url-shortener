using System.Security.Cryptography;

namespace UrlShortener.Api.Services;

/// <summary>Generates random, URL-safe base62 short codes using a cryptographic RNG.</summary>
public sealed class ShortCodeGenerator
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public string Generate(int length)
    {
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length));

        var chars = new char[length];
        Span<byte> bytes = stackalloc byte[length];
        RandomNumberGenerator.Fill(bytes);
        for (var i = 0; i < length; i++)
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        return new string(chars);
    }
}
