namespace Goodtocode.AgentStart.Core.Application.Common.Auth;

public struct UserRoles
{
    public const string Administrator = "Administrator";
    public const string Contributor = "Contributor";
    public const string Member = "Member";
    public const string Reader = "Reader";
}

/// <summary>
/// Represents the authenticated user's context in the domain, including identity and authorization state.
/// </summary>
/// <remarks>This class encapsulates user identity information and provides role-based authorization logic
/// through computed properties (CanView, CanEdit, CanDelete).</remarks>
public class UserContext() : IUserContext
{
    public Guid OwnerId { get; private set; }
    public Guid TenantId { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public IEnumerable<string> Roles { get; private set; } = [];
    public bool CanView =>
        Roles.Contains(UserRoles.Reader) ||
        Roles.Contains(UserRoles.Member) ||
        Roles.Contains(UserRoles.Contributor) ||
        Roles.Contains(UserRoles.Administrator);
    public bool CanEdit =>
        Roles.Contains(UserRoles.Member) ||
        Roles.Contains(UserRoles.Contributor) ||
        Roles.Contains(UserRoles.Administrator);
    public bool CanDelete => Roles.Contains(UserRoles.Administrator);

    public static UserContext Create(IClaimsReader claimsReader)
    {
        return new UserContext
        {
            OwnerId = claimsReader.ObjectId,
            TenantId = claimsReader.TenantId,
            FirstName = claimsReader.FirstName,
            LastName = claimsReader.LastName,
            Email = claimsReader.Email,
            Roles = claimsReader.Roles
        };
    }

}