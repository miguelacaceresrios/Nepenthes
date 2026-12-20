using Nepenthes.Domain.Common;

namespace Nepenthes.Domain.Catalog;

public sealed class Category
{
    public const int NameMaxLength = 60;
    public const int DescriptionMaxLength = 250;

    private Category()
    {
    }

    public Category(string name, string? description)
    {
        Update(name, description);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    public void Update(string name, string? description)
    {
        Name = Guard.Required(name, "nombre", NameMaxLength);
        Description = Guard.Optional(description, "descripción", DescriptionMaxLength);
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
