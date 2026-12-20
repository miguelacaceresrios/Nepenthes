namespace Nepenthes.Infrastructure.Persistence.Seed;

/// <summary>Catálogo de ejemplo de bebidas en envase cerrado, con precios en pesos colombianos.</summary>
internal static class SampleCatalog
{
    public static readonly (string Name, string Description)[] Categories =
    [
        ("Agua", "Agua embotellada con y sin gas"),
        ("Nepenthesntes", "Bebidas isotónicas y con electrolitos"),
        ("Energéticas", "Bebidas energizantes"),
        ("Proteína lista para tomar", "Batidos de proteína en envase cerrado"),
        ("Bebidas funcionales", "Bebidas con vitaminas y otros añadidos"),
    ];

    public static readonly string[] Brands =
    [
        "Nestlé Pure Life", "Gatorade", "Powerade", "Electrolit", "Red Bull", "Monster Energy", "Premier Protein", "Muscle Milk", "Vitaminwater",
    ];

    public static readonly (string Name, string Abbreviation)[] Units =
    [
        ("Botella", "bot"),
        ("Lata", "lata"),
        ("Tetrapak", "tetra"),
        ("Unidad", "und"),
    ];

    public static readonly SampleProduct[] Products =
    [
        new("AGU-600", "7702000000011", "Agua sin gas 600 ml", "Agua", "Nestlé Pure Life", "Botella", 1200m, 2500m, 24, 96, 10),
        new("AGU-GAS-600", "7702000000028", "Agua con gas 600 ml", "Agua", "Nestlé Pure Life", "Botella", 1600m, 3000m, 12, 36, 3),
        new("AGU-1500", "7702000000035", "Agua sin gas 1.5 L", "Agua", "Nestlé Pure Life", "Botella", 2300m, 4500m, 6, 18, 2),
        new("GAT-500-NAR", "7702000000042", "Gatorade Naranja 500 ml", "Nepenthesntes", "Gatorade", "Botella", 2800m, 4500m, 12, 48, 7),
        new("GAT-500-UVA", "7702000000059", "Gatorade Uva 500 ml", "Nepenthesntes", "Gatorade", "Botella", 2800m, 4500m, 12, 40, 5),
        new("POW-500-MOR", "7702000000066", "Powerade Mora Azul 500 ml", "Nepenthesntes", "Powerade", "Botella", 2600m, 4200m, 12, 36, 4),
        new("ELE-625-COCO", "7702000000073", "Electrolit Coco 625 ml", "Nepenthesntes", "Electrolit", "Botella", 5200m, 8000m, 8, 24, 3),
        new("RB-250", "7702000000080", "Red Bull 250 ml", "Energéticas", "Red Bull", "Lata", 5200m, 8000m, 12, 36, 5),
        new("RB-250-SF", "7702000000097", "Red Bull Sugar Free 250 ml", "Energéticas", "Red Bull", "Lata", 5200m, 8000m, 6, 8, 2),
        new("MON-473", "7702000000103", "Monster Energy 473 ml", "Energéticas", "Monster Energy", "Lata", 5800m, 9000m, 10, 30, 4),
        new("MON-473-ULT", "7702000000110", "Monster Ultra Zero 473 ml", "Energéticas", "Monster Energy", "Lata", 5800m, 9000m, 6, 5, 2),
        new("PRE-325-CHO", "7702000000127", "Premier Protein Chocolate 325 ml", "Proteína lista para tomar", "Premier Protein", "Tetrapak", 11000m, 16000m, 6, 18, 3),
        new("PRE-325-VAI", "7702000000134", "Premier Protein Vainilla 325 ml", "Proteína lista para tomar", "Premier Protein", "Tetrapak", 11000m, 16000m, 6, 12, 2),
        new("MM-414-CHO", "7702000000141", "Muscle Milk Chocolate 414 ml", "Proteína lista para tomar", "Muscle Milk", "Botella", 12500m, 18000m, 4, 3, 1),
        new("VIT-500-ENE", "7702000000158", "Vitaminwater Energy 500 ml", "Bebidas funcionales", "Vitaminwater", "Botella", 3900m, 6500m, 6, 20, 2),
    ];

    public static readonly (string Name, string TaxId, string Contact, string Phone, string Email, string Address)[] Suppliers =
    [
        ("Distribuidora Deportiva del Norte S.A.S.", "900123456-7", "Laura Gómez", "+57 300 000 0001", "pedidos@distribuidora-norte.example", "Calle 100 # 15-20"),
        ("Bebidas Express Ltda.", "900765432-1", "Andrés Rojas", "+57 300 000 0002", "ventas@bebidas-express.example", "Carrera 50 # 80-10"),
    ];
}

/// <param name="Popularity">Peso relativo para simular ventas de demostración.</param>
internal sealed record SampleProduct(
    string Sku,
    string Barcode,
    string Name,
    string Category,
    string Brand,
    string Unit,
    decimal Cost,
    decimal Price,
    int MinimumStock,
    int InitialStock,
    int Popularity);
