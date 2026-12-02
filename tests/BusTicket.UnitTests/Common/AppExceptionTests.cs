using BusTicket.Application.Common.Errors;
using BusTicket.Domain.Common;
using BusTicket.Contracts.Common;

namespace BusTicket.UnitTests.Common;

public sealed class AppExceptionTests
{
    [Fact]
    public void NotFound_uses_not_found_code_and_kind()
    {
        var exception = AppException.NotFound();

        Assert.Equal(ErrorKind.NotFound, exception.Kind);
        Assert.Equal(ErrorCodes.NotFound, exception.Code);
        Assert.Empty(exception.Extensions);
    }

    [Fact]
    public void Conflict_keeps_custom_code_and_extensions()
    {
        var extensions = new Dictionary<string, object?> { ["conflictingDates"] = new[] { "2026-12-24" } };

        var exception = AppException.Conflict("bus_schedule_conflict", "Bus is already scheduled.", extensions);

        Assert.Equal(ErrorKind.Conflict, exception.Kind);
        Assert.Equal("bus_schedule_conflict", exception.Code);
        Assert.Same(extensions, exception.Extensions);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_blank_code(string code)
    {
        Assert.Throws<ArgumentException>(() => new AppException(ErrorKind.Conflict, code, "message"));
    }

    [Fact]
    public void DomainException_exposes_code_and_message()
    {
        var exception = new DomainException("gender_rule_violation", "Adjacent seat rule violated.");

        Assert.Equal("gender_rule_violation", exception.Code);
        Assert.Equal("Adjacent seat rule violated.", exception.Message);
    }
}
