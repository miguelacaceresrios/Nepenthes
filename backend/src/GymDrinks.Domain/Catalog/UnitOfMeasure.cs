using GymDrinks.Domain.Common;

namespace GymDrinks.Domain.Catalog;

public sealed class UnitOfMeasure
{
    public const int NameMaxLength = 40;
    public const int AbbreviationMaxLength = 10;

    private UnitOfMeasure()
    {
    }

    public UnitOfMeasure(string name, string abbreviation)
    {
        Update(name, abbreviation);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Abbreviation { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public void Update(string name, string abbreviation)
    {
        Name = Guard.Required(name, "nombre", NameMaxLength);
        Abbreviation = Guard.Required(abbreviation, "abreviatura", AbbreviationMaxLength);
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
