namespace Api.Products;

public interface IProductRepository
{
    IReadOnlyList<Product> GetAll();

    Product? GetById(int id);

    Product Add(string name, decimal price);
}