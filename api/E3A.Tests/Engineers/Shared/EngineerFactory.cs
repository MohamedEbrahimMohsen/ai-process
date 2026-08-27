using E3A.Domain.Engineers;

namespace E3A.Tests.Engineers.Shared;

public static class EngineerFactory
{
    public const string DefaultDisplayName = "Dive Backend Engineer";
    public const string DefaultSlug = "dive-backend-engineer";

    public static Engineer Draft(Guid ownerUserId, string displayName = DefaultDisplayName, string slug = DefaultSlug, DateTimeOffset? creationDate = null)
    {
        var engineer = Engineer.Create(ownerUserId, slug, displayName, "A backend engineer.", ["dotnet", "ddd"]);

        if (creationDate != null)
        {
            engineer.CreationDate = creationDate.Value;
        }

        return engineer;
    }
}
