using SIMS.Domain.Entities;

namespace SIMS.Domain.Factories;

// Factory Method: subclasses decide how to construct an Identity user.
// Persisting the user and assigning its role remain the caller's responsibility.
public abstract class UserFactory
{
    public abstract string Role { get; }
    public abstract AppUser CreateUser(string identifier, string firstName, string lastName);

    protected static AppUser CreateIdentityUser(string email, string firstName, string lastName) => new()
    {
        UserName = email,
        Email = email,
        EmailConfirmed = true,
        FirstName = firstName.Trim(),
        LastName = lastName.Trim()
    };
}

public sealed class StudentFactory : UserFactory
{
    public override string Role => "Student";
    public static string EmailFor(string studentId) => studentId.Trim().ToLowerInvariant() + "@sims.com";

    public override AppUser CreateUser(string identifier, string firstName, string lastName) =>
        CreateIdentityUser(EmailFor(identifier), firstName, lastName);
}

public sealed class FacultyFactory : UserFactory
{
    public override string Role => "Faculty";

    public override AppUser CreateUser(string identifier, string firstName, string lastName) =>
        CreateIdentityUser(identifier.Trim(), firstName, lastName);
}
