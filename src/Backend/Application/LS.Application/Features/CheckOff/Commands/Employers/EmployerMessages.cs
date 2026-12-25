namespace LS.Application.Features.CheckOff.Commands.Employers;

internal static class EmployerMessages
{
    public const string NotFound = "Employer not found.";
    public const string Inactive = "This employer is inactive.";

    public static string NameTaken(string name) => $"An employer named {name} already exists.";
}
