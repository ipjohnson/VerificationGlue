using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of item 4 of "Facts from the user's code" in docs/design/generated-data.md: the EF Core attributes of an
/// entity and the calls of each <c>IEntityTypeConfiguration&lt;T&gt;</c> of the compilation become declared rules. A key
/// or a unique index makes a member unique in a test, and a foreign key reads the key of its navigation or of the
/// principal above it. Each spec also compiles the output against VerificationGlue.Data and EF Core.
/// </summary>
public class EntityMappingSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.ComponentModel.DataAnnotations.Schema;
        using Microsoft.EntityFrameworkCore;
        using Microsoft.EntityFrameworkCore.Metadata.Builders;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void The_configurations_of_the_eShop_catalog_give_lengths_and_foreign_keys_by_convention()
    {
        var (harness, run) = Run("""
            namespace eShop.Catalog.API.Model;

            public class CatalogBrand
            {
                public int Id { get; set; }
                public string Brand { get; set; } = "";
            }

            public class CatalogType
            {
                public int Id { get; set; }
                public string Type { get; set; } = "";
            }

            public class CatalogItem
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string Description { get; set; } = "";
                public decimal Price { get; set; }
                public string PictureFileName { get; set; } = "";
                public int CatalogTypeId { get; set; }
                public CatalogType CatalogType { get; set; } = null!;
                public int CatalogBrandId { get; set; }
                public CatalogBrand CatalogBrand { get; set; } = null!;
                public int AvailableStock { get; set; }
                public int RestockThreshold { get; set; }
                public int MaxStockThreshold { get; set; }
                public bool OnReorder { get; set; }
            }

            class CatalogBrandEntityTypeConfiguration : IEntityTypeConfiguration<CatalogBrand>
            {
                public void Configure(EntityTypeBuilder<CatalogBrand> builder)
                {
                    builder.Property(cb => cb.Brand)
                        .HasMaxLength(100);
                }
            }

            class CatalogTypeEntityTypeConfiguration : IEntityTypeConfiguration<CatalogType>
            {
                public void Configure(EntityTypeBuilder<CatalogType> builder)
                {
                    builder.Property(cb => cb.Type)
                        .HasMaxLength(100);
                }
            }

            class CatalogItemEntityTypeConfiguration : IEntityTypeConfiguration<CatalogItem>
            {
                public void Configure(EntityTypeBuilder<CatalogItem> builder)
                {
                    builder.Property(ci => ci.Name)
                        .HasMaxLength(50);

                    builder.HasOne(ci => ci.CatalogBrand)
                        .WithMany();

                    builder.HasOne(ci => ci.CatalogType)
                        .WithMany();

                    builder.HasIndex(ci => ci.Name);
                }
            }

            public static class Calls
            {
                public static CatalogItem Make() => Generate.A<CatalogItem>();
            }
            """);

        Snapshot.Match(typeof(EntityMappingSpecs), nameof(The_configurations_of_the_eShop_catalog_give_lengths_and_foreign_keys_by_convention), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Key_Index_PrimaryKey_and_ForeignKey_attributes_give_unique_members_and_foreign_keys()
    {
        var (harness, run) = Run("""
            namespace Blogging;

            [Index(nameof(Url), IsUnique = true)]
            public class Blog
            {
                [Key]
                public int BlogId { get; set; }

                [MaxLength(200)]
                public string Url { get; set; } = "";

                public List<Post> Posts { get; set; } = [];
            }

            [Index(nameof(BlogId), nameof(Slug), IsUnique = true)]
            public class Post
            {
                public int PostId { get; set; }

                [Required, MaxLength(80)]
                public string Slug { get; set; } = "";

                public string Title { get; set; } = "";

                public int BlogId { get; set; }

                [ForeignKey(nameof(BlogId))]
                public Blog Blog { get; set; } = null!;

                public int? AuthorId { get; set; }

                [ForeignKey(nameof(AuthorId))]
                public Person? Author { get; set; }
            }

            public class Person
            {
                public int PersonId { get; set; }
                public string Name { get; set; } = "";
            }

            public class Tag
            {
                [Key]
                public string Label { get; set; } = "";
            }

            [PrimaryKey(nameof(PostId), nameof(TagLabel))]
            public class PostTag
            {
                [ForeignKey(nameof(Post))]
                public int PostId { get; set; }

                public Post Post { get; set; } = null!;

                [ForeignKey(nameof(Tag))]
                public string TagLabel { get; set; } = "";

                public Tag Tag { get; set; } = null!;
            }

            public static class Calls
            {
                public static Blog Blog() => Generate.A<Blog>();
                public static PostTag Tagged() => Generate.A<PostTag>();
            }
            """);

        Snapshot.Match(typeof(EntityMappingSpecs), nameof(Key_Index_PrimaryKey_and_ForeignKey_attributes_give_unique_members_and_foreign_keys), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_calls_of_a_configuration_give_keys_unique_indexes_and_each_side_of_a_relationship()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public class Customer
            {
                public int Id { get; set; }
                public string Email { get; set; } = "";
                public string? Name { get; set; }
                public List<Order> Orders { get; set; } = [];
            }

            public class Order
            {
                public List<OrderLine> Lines { get; set; } = [];
                public Guid Number { get; set; }
                public int CustomerId { get; set; }
                public Customer Customer { get; set; } = null!;
            }

            public class OrderLine
            {
                public int Id { get; set; }
                public Guid OrderNumber { get; set; }
                public int LineNumber { get; set; }
                public string Sku { get; set; } = "";
            }

            public class Review
            {
                public int Id { get; set; }
                public string CustomerEmail { get; set; } = "";
                public Customer? Customer { get; set; }
            }

            public class User
            {
                public int Id { get; set; }
                public string Login { get; set; } = "";
                public Profile? Profile { get; set; }
            }

            public class Profile
            {
                public int Id { get; set; }
                public long UserId { get; set; }
                public User User { get; set; } = null!;
            }

            public class Shipment
            {
                public int Id { get; set; }
                public int OrderPart { get; set; }
                public int OrderSuffix { get; set; }
            }

            class CustomerConfiguration : IEntityTypeConfiguration<Customer>
            {
                public void Configure(EntityTypeBuilder<Customer> builder)
                {
                    builder.HasKey(c => c.Id);
                    builder.Property(c => c.Email).HasMaxLength(120).IsRequired();
                    builder.Property(c => c.Name).IsRequired().HasMaxLength(40);
                    builder.HasIndex(c => c.Email).IsUnique();
                    builder.HasMany(c => c.Orders).WithOne(o => o.Customer).HasForeignKey(o => o.CustomerId).IsRequired();
                }
            }

            class OrderConfiguration : IEntityTypeConfiguration<Order>
            {
                public void Configure(EntityTypeBuilder<Order> builder)
                {
                    builder.HasKey(o => o.Number);
                    builder.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderNumber);
                }
            }

            class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
            {
                public void Configure(EntityTypeBuilder<OrderLine> builder)
                {
                    builder.HasIndex(l => new { l.OrderNumber, l.LineNumber }).IsUnique();
                    builder.HasAlternateKey(nameof(OrderLine.Sku));
                    builder.HasIndex(l => l.Id).IsUnique(false);
                }
            }

            class ReviewConfiguration : IEntityTypeConfiguration<Review>
            {
                public void Configure(EntityTypeBuilder<Review> builder)
                {
                    builder.HasOne(r => r.Customer).WithMany().HasForeignKey(r => r.CustomerEmail).HasPrincipalKey(c => c.Email);
                }
            }

            class ProfileConfiguration : IEntityTypeConfiguration<Profile>
            {
                public void Configure(EntityTypeBuilder<Profile> builder)
                {
                    builder.HasOne(p => p.User).WithOne(u => u.Profile).HasForeignKey<Profile>(p => p.UserId);
                }
            }

            class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
            {
                public void Configure(EntityTypeBuilder<Shipment> builder)
                {
                    builder.HasOne<Order>().WithMany().HasForeignKey(s => new { s.OrderPart, s.OrderSuffix });
                }
            }

            public static class Calls
            {
                public static Customer Customer() => Generate.A<Customer>();
                public static Review Review() => Generate.A<Review>();
                public static Profile Profile() => Generate.A<Profile>();
                public static Shipment Shipment() => Generate.A<Shipment>();
            }
            """);

        Snapshot.Match(typeof(EntityMappingSpecs), nameof(The_calls_of_a_configuration_give_keys_unique_indexes_and_each_side_of_a_relationship), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_compilation_without_EF_Core_reads_Key_and_ForeignKey_by_name()
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", """
                using System.ComponentModel.DataAnnotations;
                using System.ComponentModel.DataAnnotations.Schema;
                using VerificationGlue.Data;

                namespace Shop;

                public class Account
                {
                    [Key]
                    public string Handle { get; set; } = "";
                }

                public class Note
                {
                    public int Id { get; set; }

                    [ForeignKey(nameof(Account))]
                    public string AccountHandle { get; set; } = "";

                    public Account Account { get; set; } = null!;
                }

                public static class Calls
                {
                    public static Note Make() => Generate.A<Note>();
                }
                """);
        var run = harness.Run();

        var plans = Plans(run);
        Assert.Contains("[Key]  declared  Handle does not repeat in a test", plans, StringComparison.Ordinal);
        Assert.Contains("[ForeignKey]  declared  AccountHandle is the Handle of Account, and Account is never null", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    /// <summary>The tables above each plan and the body of each plan's <c>Create</c> and <c>Populate</c>, from the generated file.</summary>
    private static string Plans(GeneratorDriverRunResult run)
    {
        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        var lines = run.Results.Single().GeneratedSources.Single().SourceText.ToString().Split('\n');
        var end = Array.FindIndex(lines, line => line.StartsWith("    file static class Values", StringComparison.Ordinal));
        return string.Join("\n", lines.Take(end)
            .Where(line => line.StartsWith("    // ", StringComparison.Ordinal) ||
                line.StartsWith("    file sealed class", StringComparison.Ordinal) ||
                (line.StartsWith("            ", StringComparison.Ordinal) && !line.StartsWith("            Plans<", StringComparison.Ordinal) && line.Trim() is not ("{" or "}" or "};")))
            .Select(line => line.StartsWith("    // Member ", StringComparison.Ordinal) ? "\n" + line.Trim() : line.Trim())).TrimStart('\n') + "\n";
    }

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [
                    .. PlatformReferences.All,
                    MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(DbContext).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(IndexAttribute).Assembly.Location),
                ])
            .WithSource("Shop.cs", Usings + source);
        return (harness, harness.Run());
    }
}
