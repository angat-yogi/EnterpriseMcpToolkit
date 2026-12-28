
using System.Security.Cryptography;
using System.Text;

namespace EnterpriseMcp.Privacy.Services;

public sealed class AesEncryptionService
{
    private readonly byte[] _key;

    private const int NonceSize = 12;
    private const int TagSize = 16;

    public AesEncryptionService(string base64Key)
    {
        _key = Convert.FromBase64String(base64Key);

        if (_key.Length != 32)
        {
            throw new ArgumentException(
                "Encryption key must be 32 bytes.");
        }
    }

    public string Encrypt(string plaintext)
    {
        byte[] plaintextBytes =
            Encoding.UTF8.GetBytes(plaintext);

        byte[] nonce =
            RandomNumberGenerator.GetBytes(NonceSize);

        byte[] ciphertext =
            new byte[plaintextBytes.Length];

        byte[] tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);

        aes.Encrypt(
            nonce,
            plaintextBytes,
            ciphertext,
            tag);

        byte[] payload = new byte[
            NonceSize + TagSize + ciphertext.Length];

        Buffer.BlockCopy(
            nonce, 0, payload, 0, NonceSize);

        Buffer.BlockCopy(
            tag, 0, payload, NonceSize, TagSize);

        Buffer.BlockCopy(
            ciphertext, 0, payload,
            NonceSize + TagSize,
            ciphertext.Length);

        return Convert.ToBase64String(payload);
    }

    public string Decrypt(string encryptedValue)
    {
        byte[] payload =
            Convert.FromBase64String(encryptedValue);

        if (payload.Length < NonceSize + TagSize)
        {
            throw new CryptographicException(
                "Invalid encrypted payload.");
        }

        byte[] nonce = payload[..NonceSize];

        byte[] tag = payload[
            NonceSize..(NonceSize + TagSize)];

        byte[] ciphertext =
            payload[(NonceSize + TagSize)..];

        byte[] plaintext =
            new byte[ciphertext.Length];

        using var aes = new AesGcm(_key, TagSize);

        aes.Decrypt(
            nonce,
            ciphertext,
            tag,
            plaintext);

        return Encoding.UTF8.GetString(plaintext);
    }
}
