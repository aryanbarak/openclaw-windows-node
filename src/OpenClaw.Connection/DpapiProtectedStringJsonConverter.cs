using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenClaw.Connection;

/// <summary>
/// Persists a secret string encrypted with Windows DPAPI for the current user, as
/// <c>dpapi:&lt;base64&gt;</c>. Reading accepts that form and legacy plaintext, so an existing
/// <c>gateways.json</c> keeps working and is re-encrypted on its next save. DPAPI exists only
/// on Windows; elsewhere values are written unchanged.
/// </summary>
internal sealed class DpapiProtectedStringJsonConverter : JsonConverter<string?>
{
    internal const string Prefix = "dpapi:";

    // Scopes the ciphertext to the Gateway registry so other DPAPI blobs are not accepted here.
    private static readonly byte[] s_entropy = Encoding.UTF8.GetBytes("SmartAgent.GatewayRegistry.Secret.v1");

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        var value = reader.GetString();
        if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal))
            return value;
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            var plain = ProtectedData.Unprotect(
                Convert.FromBase64String(value[Prefix.Length..]),
                s_entropy,
                DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            // Written by another Windows user or machine: treat the token as absent so the
            // connection reports an authentication problem and the Owner enters it again.
            return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        if (value.Length == 0 || !OperatingSystem.IsWindows())
        {
            writer.WriteStringValue(value);
            return;
        }

        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), s_entropy, DataProtectionScope.CurrentUser);
        writer.WriteStringValue(Prefix + Convert.ToBase64String(protectedBytes));
    }
}
