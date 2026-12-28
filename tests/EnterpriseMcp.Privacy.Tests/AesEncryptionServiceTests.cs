
using System.Security.Cryptography;
using EnterpriseMcp.Privacy.Services;
using Xunit;

namespace EnterpriseMcp.Privacy.Tests;

public class AesEncryptionServiceTests
{
    private readonly AesEncryptionService _service;

    public AesEncryptionServiceTests()
    {
        var key = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32));

        _service = new AesEncryptionService(key);
    }

    [Fact]
    public void Encrypt_ShouldNotReturnPlaintext()
    {
        const string customerNumber = "100";

        var encrypted = _service.Encrypt(customerNumber);

        Assert.NotEqual(customerNumber, encrypted);
    }

    [Fact]
    public void Decrypt_ShouldReturnOriginalCustomerNumber()
    {
        const string customerNumber = "100";

        var encrypted = _service.Encrypt(customerNumber);
        var decrypted = _service.Decrypt(encrypted);

        Assert.Equal(customerNumber, decrypted);
    }

    [Fact]
    public void Encrypt_SameValue_ShouldProduceDifferentCiphertext()
    {
        var first = _service.Encrypt("100");
        var second = _service.Encrypt("100");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Decrypt_WithWrongKey_ShouldFail()
    {
        var encrypted = _service.Encrypt("100");

        var wrongKey = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32));

        var anotherService =
            new AesEncryptionService(wrongKey);

        Assert.ThrowsAny<CryptographicException>(
            () => anotherService.Decrypt(encrypted));
    }

    [Fact]
    public void Decrypt_TamperedCiphertext_ShouldFail()
    {
        var encrypted = _service.Encrypt("100");

        var bytes = Convert.FromBase64String(encrypted);

        bytes[^1] ^= 0x01;

        var tampered = Convert.ToBase64String(bytes);

        Assert.ThrowsAny<CryptographicException>(
            () => _service.Decrypt(tampered));
    }
}
