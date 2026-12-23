namespace Api.Products;

public class InMemoryProductRepository : IProductRepository
{
    private readonly List<Product> _products =
    [
        new(1, "Monitor 27 cali", 1299.99m),
        new(2, "Klawiatura mechaniczna", 249.50m),
    ];

    private readonly object _lock = new();
    private int _nextId = 3;

    public IReadOnlyList<Product> GetAll()
    {
        lock (_lock)
        {
            return _products.ToList();
        }
    }

    public Product? GetById(int id)
    {
        lock (_lock)
        {
            return _products.Find(product => product.Id == id);
        }
    }

    public Product Add(string name, decimal price)
    {
        lock (_lock)
        {
            var product = new Product(_nextId, name, price);
            _products.Add(product);
            _nextId++;
            return product;
        }
    }
}