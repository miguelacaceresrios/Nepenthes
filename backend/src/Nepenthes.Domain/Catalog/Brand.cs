using Nepenthes.Domain.Common;

namespace Nepenthes.Domain.Catalog;

public sealed class Brand
{
    public const int NameMaxLength = 60;

    private Brand()
    {
    }

    public Brand(string name)
    {
        Rename(name);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public void Rename(string name) => Name = Guard.Required(name, "nombre", NameMaxLength);

    public void SetActive(bool isActive) => IsActive = isActive;
}
