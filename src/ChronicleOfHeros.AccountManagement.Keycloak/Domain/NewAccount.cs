namespace ChronicleOfHeros.AccountManagement.Keycloak.Domain;

internal sealed record NewAccount(string Username, string? FirstName, string? LastName, bool Player, bool Operator)
{
    internal bool IsValid =>
        Username.Length is >= 3 and <= 255
        && !Username.Any(char.IsWhiteSpace)
        && !Username.Any(char.IsControl)
        && (FirstName?.Length ?? 0) <= 255
        && (LastName?.Length ?? 0) <= 255;
}
