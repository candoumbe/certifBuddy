using System.Diagnostics.CodeAnalysis;

namespace CertifBuddy.Core;

public static class DeckIdentifier
{
    public static bool IsValid([NotNullWhen(true)] string? value) =>
        !string.IsNullOrEmpty(value)
        && char.IsAsciiLetterOrDigit(value[0])
        && char.IsAsciiLetterOrDigit(value[^1])
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');

    public static string Normalize(string? value, string path)
    {
        if (!IsValid(value))
        {
            throw DeckDiagnostics.Invalid("UID_INVALID",
                "l’identifiant doit commencer et finir par une lettre ASCII ou un chiffre, avec uniquement _ et - à l’intérieur", path);
        }

        return value.ToUpperInvariant();
    }
}
