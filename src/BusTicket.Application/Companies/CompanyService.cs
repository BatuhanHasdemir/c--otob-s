using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Companies;
using BusTicket.Domain.Companies;
using Microsoft.EntityFrameworkCore;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Companies;

/// <summary>Platform admin use cases: companies and their admin accounts.</summary>
public interface ICompanyService
{
    Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken cancellationToken);

    Task<CompanyDto> GetAsync(Guid companyId, CancellationToken cancellationToken);

    Task<CompanyDto> CreateAsync(CreateCompanyRequest request, CancellationToken cancellationToken);

    /// <summary>Renames and/or (de)activates. Deactivation closes the company and ends its admins' sessions.</summary>
    Task<CompanyDto> UpdateAsync(Guid companyId, UpdateCompanyRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyAdminDto>> ListAdminsAsync(Guid companyId, CancellationToken cancellationToken);

    Task<CompanyAdminDto> CreateAdminAsync(Guid companyId, CreateCompanyAdminRequest request, CancellationToken cancellationToken);

    /// <summary>(De)activates a company admin. Deactivation ends all of the admin's sessions.</summary>
    Task SetAdminActiveAsync(Guid companyId, Guid userId, bool isActive, CancellationToken cancellationToken);
}

public sealed class CompanyService(
    IApplicationDbContext db,
    IIdentityService identity,
    IAuthService authService) : ICompanyService
{
    public async Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.Companies
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CompanyDto(c.Id, c.Name, c.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<CompanyDto> GetAsync(Guid companyId, CancellationToken cancellationToken) =>
        ToDto(await FindAsync(companyId, cancellationToken));

    public async Task<CompanyDto> CreateAsync(CreateCompanyRequest request, CancellationToken cancellationToken)
    {
        var company = Company.Create(request.Name);
        await EnsureNameAvailableAsync(company, cancellationToken);

        db.Companies.Add(company);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(company);
    }

    public async Task<CompanyDto> UpdateAsync(Guid companyId, UpdateCompanyRequest request, CancellationToken cancellationToken)
    {
        var company = await FindAsync(companyId, cancellationToken);
        company.Rename(request.Name);
        await EnsureNameAvailableAsync(company, cancellationToken);

        var closed = false;
        if (request.IsActive!.Value)
        {
            company.Activate();
        }
        else
        {
            closed = company.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        if (closed)
        {
            // Sign-in and refresh already refuse admins of an inactive company; revoking makes it immediate.
            var adminIds = await identity.GetCompanyAdminIdsAsync(company.Id, cancellationToken);
            await authService.RevokeAllForUsersAsync(adminIds, cancellationToken);
        }

        return ToDto(company);
    }

    public async Task<IReadOnlyList<CompanyAdminDto>> ListAdminsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await FindAsync(companyId, cancellationToken);
        return await identity.ListCompanyAdminsAsync(companyId, cancellationToken);
    }

    public async Task<CompanyAdminDto> CreateAdminAsync(
        Guid companyId, CreateCompanyAdminRequest request, CancellationToken cancellationToken)
    {
        var company = await FindAsync(companyId, cancellationToken);
        if (!company.IsActive)
        {
            throw AppException.Conflict(ErrorCodes.CompanyInactive, "Admins cannot be added to an inactive company.");
        }

        return await identity.CreateCompanyAdminAsync(
            company.Id, request.Email.Trim(), request.FullName.Trim(), request.Password, cancellationToken);
    }

    public async Task SetAdminActiveAsync(Guid companyId, Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        await FindAsync(companyId, cancellationToken);

        if (!await identity.SetCompanyAdminActiveAsync(companyId, userId, isActive, cancellationToken))
        {
            throw AppException.NotFound("Company admin not found.");
        }

        if (!isActive)
        {
            await authService.RevokeAllForUserAsync(userId, cancellationToken);
        }
    }

    private async Task<Company> FindAsync(Guid companyId, CancellationToken cancellationToken) =>
        await db.Companies.SingleOrDefaultAsync(c => c.Id == companyId, cancellationToken)
        ?? throw AppException.NotFound("Company not found.");

    private async Task EnsureNameAvailableAsync(Company company, CancellationToken cancellationToken)
    {
        var taken = await db.Companies.AnyAsync(
            c => c.NormalizedName == company.NormalizedName && c.Id != company.Id, cancellationToken);
        if (taken)
        {
            throw AppException.Conflict(ErrorCodes.CompanyNameTaken, "A company with this name already exists.");
        }
    }

    private static CompanyDto ToDto(Company company) => new(company.Id, company.Name, company.IsActive);
}
