using ApartmentLedger.Application.Common.Models;

namespace ApartmentLedger.Application.Features.Users;

public interface IUserService
{
    Task<PagedResult<UserDto>> GetPagedAsync(UserQuery query, CancellationToken ct);
    Task<UserDto> GetByIdAsync(string id, CancellationToken ct);
    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<UserDto> UpdateAsync(string id, UpdateUserRequest request, CancellationToken ct);
    Task<UserDto> SetActiveAsync(string id, bool isActive, CancellationToken ct);
    Task ResetPasswordAsync(string id, ResetPasswordRequest request, CancellationToken ct);

    /// <summary>Active flat-owner accounts, for the owner picker of Admins and ApartmentAdmins.</summary>
    Task<IReadOnlyList<OwnerOptionDto>> GetOwnerOptionsAsync(CancellationToken ct);
}
