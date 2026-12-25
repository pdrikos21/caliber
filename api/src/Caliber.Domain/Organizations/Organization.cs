using Caliber.Domain.Common;

namespace Caliber.Domain.Organizations;

/// <summary>
/// A company that uses Caliber. Everything a recruiter creates belongs to one organization
/// and is invisible to all others.
/// </summary>
public sealed class Organization
{
    /// <summary>Creates an active organization.</summary>
    /// <param name="name">Name of the company, up to 200 characters.</param>
    public Organization(string name)
    {
        Id = Guid.CreateVersion7();
        Name = Guard.Text(name, 200, "organization.name", "The name");
        IsActive = true;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Organization() => Name = null!;

    /// <summary>Identity of the organization.</summary>
    public Guid Id { get; private set; }

    /// <summary>Name of the company.</summary>
    public string Name { get; private set; }

    /// <summary>False while an Admin has suspended the organization. Its people then cannot sign in.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Changes the name.</summary>
    public void Rename(string name) => Name = Guard.Text(name, 200, "organization.name", "The name");

    /// <summary>Blocks the organization without deleting its data. Repeating it changes nothing.</summary>
    public void Suspend() => IsActive = false;

    /// <summary>Lifts a suspension. Repeating it changes nothing.</summary>
    public void Activate() => IsActive = true;

    /// <summary>Throws while the organization is suspended.</summary>
    public void EnsureActive() =>
        Guard.Against(!IsActive, "organization.suspended", "This organization is suspended.");
}
