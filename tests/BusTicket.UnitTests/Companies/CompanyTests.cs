using BusTicket.Domain.Common;
using BusTicket.Domain.Companies;

namespace BusTicket.UnitTests.Companies;

public sealed class CompanyTests
{
    [Fact]
    public void Create_cleans_the_name_and_starts_active()
    {
        var company = Company.Create("  Anadolu   Turizm ");

        Assert.Equal("Anadolu Turizm", company.Name);
        Assert.Equal("ANADOLU TURİZM", company.NormalizedName);
        Assert.True(company.IsActive);
        Assert.NotEqual(Guid.Empty, company.Id);
    }

    [Theory]
    [InlineData("kamil koç", "KAMİL KOÇ")]
    [InlineData("Kamil Koç", "kamil   koç")]
    [InlineData("ığdır seyahat", "IĞDIR SEYAHAT")]
    public void Names_that_differ_only_in_case_have_the_same_key(string first, string second) =>
        Assert.Equal(Company.Create(first).NormalizedName, Company.Create(second).NormalizedName);

    [Fact]
    public void Dotted_and_dotless_i_are_different_letters() =>
        Assert.NotEqual(Company.Create("Işık").NormalizedName, Company.Create("İşik").NormalizedName);

    [Fact]
    public void Deactivate_reports_whether_the_company_was_active()
    {
        var company = Company.Create("Test Firma");

        Assert.True(company.Deactivate());
        Assert.False(company.IsActive);
        Assert.False(company.Deactivate());

        company.Activate();
        Assert.True(company.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("X")]
    public void Invalid_name_is_rejected(string name)
    {
        var exception = Assert.Throws<DomainException>(() => Company.Create(name));
        Assert.Equal("invalid_company_name", exception.Code);
    }

    [Fact]
    public void Rename_updates_the_key()
    {
        var company = Company.Create("Eski Ad");

        company.Rename("yeni ad");

        Assert.Equal("yeni ad", company.Name);
        Assert.Equal("YENİ AD", company.NormalizedName);
    }
}
