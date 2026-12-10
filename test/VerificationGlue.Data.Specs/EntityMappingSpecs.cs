using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VerificationGlue.Data.Specs.Entities
{
    public class Customer
    {
        public int Id { get; set; }

        public string Email { get; set; } = "";

        public string? Name { get; set; }

        public List<Order> Orders { get; set; } = [];
    }

    [Index(nameof(Code), IsUnique = true)]
    public class Order
    {
        public List<OrderLine> Lines { get; set; } = [];

        [Key]
        public int Number { get; set; }

        [MaxLength(12)]
        public string Code { get; set; } = "";

        public int CustomerId { get; set; }

        public Customer Customer { get; set; } = null!;
    }

    public class OrderLine
    {
        public int Id { get; set; }

        public int OrderNumber { get; set; }

        public int LineNumber { get; set; }

        [ForeignKey(nameof(Product))]
        public string ProductSku { get; set; } = "";

        public Product Product { get; set; } = null!;

        public int Quantity { get; set; }
    }

    public class Product
    {
        [Key]
        public string Sku { get; set; } = "";

        [MaxLength(40)]
        public string Name { get; set; } = "";
    }

    internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Email).HasMaxLength(80).IsRequired();
            builder.Property(c => c.Name).IsRequired().HasMaxLength(40);
            builder.HasIndex(c => c.Email).IsUnique();
            builder.HasMany(c => c.Orders).WithOne(o => o.Customer).HasForeignKey(o => o.CustomerId);
        }
    }

    internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder) =>
            builder.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderNumber);
    }

    internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
    {
        public void Configure(EntityTypeBuilder<OrderLine> builder)
        {
            builder.HasKey(l => l.Id);
            builder.HasIndex(l => new { l.OrderNumber, l.LineNumber }).IsUnique();
        }
    }

    internal sealed class StoreContext(DbContextOptions<StoreContext> options) : DbContext(options)
    {
        public DbSet<Customer> Customers => Set<Customer>();

        public DbSet<Order> Orders => Set<Order>();

        public DbSet<Product> Products => Set<Product>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new CustomerConfiguration());
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
            modelBuilder.ApplyConfiguration(new OrderLineConfiguration());
        }
    }

    /// <summary>
    /// Item 4 of "Facts from the user's code" in docs/design/generated-data.md, run: the values that the plans of EF Core
    /// entities make save to a SQLite database, which checks their keys, unique indexes, lengths of the model and
    /// foreign keys, and each foreign key holds the key of its parent before EF Core fixes it up.
    /// </summary>
    public class EntityMappingSpecs
    {
        [VerifyTest]
        public void Customers_save_with_keys_and_unique_indexes_that_do_not_repeat_and_foreign_keys_that_point_at_their_parents()
        {
            using var scope = Generate.Scope(21);
            var customers = Generate.Many<Customer>(20);

            var orders = customers.SelectMany(customer => customer.Orders).ToList();
            Assert.All(customers, customer => Assert.All(customer.Orders, order =>
            {
                Assert.Same(customer, order.Customer);
                Assert.Equal(customer.Id, order.CustomerId);
            }));
            Assert.All(orders, order => Assert.All(order.Lines, line =>
            {
                Assert.Equal(order.Number, line.OrderNumber);
                Assert.Equal(line.Product.Sku, line.ProductSku);
            }));
            Assert.Equal(customers.Count, customers.Select(customer => customer.Email).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(customers, customer => Assert.NotNull(customer.Name));
            Assert.Equal(orders.Count, orders.Select(order => order.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(orders, order => Assert.InRange(order.Code.Length, 1, 12));

            Assert.Equal(customers.Count, Save(customers));
        }

        [VerifyTest]
        public void An_order_made_alone_gets_a_customer_whose_key_it_holds_and_saves()
        {
            using var scope = Generate.Scope(22);
            var order = Generate.A<Order>();

            Assert.NotNull(order.Customer);
            Assert.Equal(order.Customer.Id, order.CustomerId);
            Assert.All(order.Lines, line => Assert.Equal(order.Number, line.OrderNumber));

            Save([order.Customer]);
        }

        [VerifyTest]
        public void A_unique_member_repeats_in_no_value_of_a_test_and_a_seed_replays_the_same_values()
        {
            List<string> Skus(long seed)
            {
                using var scope = Generate.Scope(seed);
                return Generate.Many<Product>(300).Select(product => product.Sku).ToList();
            }

            var skus = Skus(23);

            Assert.Equal(300, skus.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(skus, Skus(23));
        }

        /// <summary>Saves <paramref name="customers"/> and the values they hold to a new in-memory database and returns the number of customers it reads back.</summary>
        private static int Save(IReadOnlyList<Customer> customers)
        {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            var options = new DbContextOptionsBuilder<StoreContext>().UseSqlite(connection).Options;
            using (var context = new StoreContext(options))
            {
                context.Database.EnsureCreated();
                context.Customers.AddRange(customers);
                context.SaveChanges();
            }

            using var check = new StoreContext(options);
            return check.Customers.Count();
        }
    }
}
