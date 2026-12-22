using System.Text.RegularExpressions;

namespace PertoPreco.Supermarkets.Api.Domain;

/// <summary>Brazilian company registry number (CNPJ) with check-digit validation (US09).</summary>
public static partial class Cnpj
{
    public static string Normalize(string? value) => DigitsOnly().Replace(value ?? "", "");

    public static bool IsValid(string? value)
    {
        var digits = Normalize(value);
        if (digits.Length != 14 || digits.Distinct().Count() == 1) return false;
        var numbers = digits.Select(c => c - '0').ToArray();
        return numbers[12] == CheckDigit(numbers, 12) && numbers[13] == CheckDigit(numbers, 13);
    }

    public static string Format(string digits) =>
        digits.Length == 14 ? $"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}" : digits;

    private static int CheckDigit(int[] numbers, int length)
    {
        int[] weights = length == 12 ? [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        var sum = 0;
        for (var i = 0; i < length; i++) sum += numbers[i] * weights[i];
        var rest = sum % 11;
        return rest < 2 ? 0 : 11 - rest;
    }

    [GeneratedRegex("[^0-9]")]
    private static partial Regex DigitsOnly();
}
