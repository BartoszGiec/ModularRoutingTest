namespace Api.Customers;

public class InMemoryCustomerRepository : ICustomerRepository
{
    private readonly List<Customer> _customers =
    [
        new(1, "Jan Kowalski", "jan.kowalski@example.com"),
        new(2, "Anna Nowak", "anna.nowak@example.com"),
    ];

    private readonly object _lock = new();
    private int _nextId = 3;

    public IReadOnlyList<Customer> GetAll()
    {
        lock (_lock)
        {
            return _customers.ToList();
        }
    }

    public Customer? GetById(int id)
    {
        lock (_lock)
        {
            return _customers.Find(customer => customer.Id == id);
        }
    }

    public Customer Add(string name, string email)
    {
        lock (_lock)
        {
            var customer = new Customer(_nextId, name, email);
            _customers.Add(customer);
            _nextId++;
            return customer;
        }
    }
}