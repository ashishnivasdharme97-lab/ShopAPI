namespace ShopAPI.Services;

internal static class CustomerPhoneNormalizer
{
    public static string? Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var trimmedPhone = phone.Trim();
        var digitCount = trimmedPhone.Count(char.IsDigit);
        var containsInvalidCharacters = trimmedPhone.Any(character =>
            !char.IsDigit(character) &&
            character is not '+' and not ' ' and not '-' and not '(' and not ')');
        var plusSignIsMisplaced =
            trimmedPhone.Count(character => character == '+') > 1 ||
            (trimmedPhone.Contains('+') && trimmedPhone[0] != '+');

        if (trimmedPhone.Length > 20 ||
            digitCount is < 7 or > 15 ||
            containsInvalidCharacters ||
            plusSignIsMisplaced)
        {
            return null;
        }

        var digits = new string(trimmedPhone.Where(char.IsDigit).ToArray());
        return trimmedPhone.StartsWith('+') ? "+" + digits : digits;
    }
}
