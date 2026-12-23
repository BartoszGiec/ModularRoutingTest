namespace Api.Customers;

public interface ICustomerRepository
{
    IReadOnlyList<Customer> GetAll();

    Customer? GetById(int id);

    Customer Add(string name, string email);
}