using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Masters;
using Mapster;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.SubTenants;

public record SubTenantDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Status { get; set; } = null!;
    public bool InheritsFromTenant { get; set; }
    public Dictionary<string, object?>? OverrideConfig { get; set; }
    public string? ShortName { get; set; }
    public string? TaxCode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset Created { get; set; }
}

public record GetSubTenantsQuery : IRequest<PagedResponse<SubTenantDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Status { get; set; }
}

public record GetSubTenantByIdQuery : IRequest<BaseResult<SubTenantDto>>
{
    public Guid Id { get; set; }
}

public record CreateSubTenantCommand : IRequest<BaseResult<Guid>>
{
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Status { get; set; } = "Active";
    public bool InheritsFromTenant { get; set; } = true;
    public Dictionary<string, object?>? OverrideConfig { get; set; }
    public string? ShortName { get; set; }
    public string? TaxCode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
}

public record UpdateSubTenantCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
    public bool KeepCode { get; set; }
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Status { get; set; } = null!;
    public bool InheritsFromTenant { get; set; }
    public Dictionary<string, object?>? OverrideConfig { get; set; }
    public string? ShortName { get; set; }
    public string? TaxCode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
}

public record DeleteSubTenantCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public class GetSubTenantsHandler(IApplicationUnitOfWork uow, IUserService userService)
    : IRequestHandler<GetSubTenantsQuery, PagedResponse<SubTenantDto>>
{
    public async Task<PagedResponse<SubTenantDto>> Handle(GetSubTenantsQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<SubTenant>();
        System.Linq.Expressions.Expression<Func<SubTenant, bool>>? filter = x => !x.IsDeleted;

        if (!string.IsNullOrWhiteSpace(request.Status))
            filter = x => !x.IsDeleted && x.Status == request.Status;

        var me = await SubTenantAccess.ResolveCurrentUserAsync(userService);
        if (SubTenantAccess.IsSubTenantAdmin(me))
        {
            var ownId = me!.SubTenantId;
            filter = x => !x.IsDeleted && x.Id == ownId;
        }

        var query = repo.GetQueryable(filter);

        return await PagingHelper.ToPagedResponseAsync<SubTenant, SubTenantDto>(
            query, q => q.OrderBy(x => x.Name), request.PageNumber, request.PageSize, ct);
    }
}

public class GetSubTenantByIdHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetSubTenantByIdQuery, BaseResult<SubTenantDto>>
{
    public async Task<BaseResult<SubTenantDto>> Handle(GetSubTenantByIdQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<SubTenant>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<SubTenantDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy công ty con"));
        return BaseResult<SubTenantDto>.Ok(entity.Adapt<SubTenantDto>());
    }
}

public class CreateSubTenantHandler(
    IApplicationUnitOfWork uow,
    IMasterUnitOfWork masterUow,
    ITenantContext tenantContext,
    IAuditLogService audit)
    : IRequestHandler<CreateSubTenantCommand, BaseResult<Guid>>
{
    public async Task<BaseResult<Guid>> Handle(CreateSubTenantCommand request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        var code = request.Code?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, "Tên và mã công ty con là bắt buộc"));

        var repo = uow.Repository<SubTenant>();
        var exists = repo.GetFirstOrDefault(x => !x.IsDeleted && x.Code == code);
        if (exists is not null)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, "Mã công ty con đã tồn tại"));

        if (!Guid.TryParse(tenantContext.TenantId, out var tenantId))
            return BaseResult<Guid>.Failure(new Error(ErrorCode.TenantNotFound, "Không tìm thấy tenant"));

        var tenant = await masterUow.Repository<Tenant>().GetByIdAsync(tenantId, ct);
        if (tenant is null || tenant.IsDeleted)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.TenantNotFound, "Không tìm thấy tenant"));

        var subTenantCount = (await repo.GetAllAsync(x => !x.IsDeleted, ct)).Count;
        if (subTenantCount >= tenant.MaxSubTenants)
            return BaseResult<Guid>.Failure(new Error(
                ErrorCode.BadRequest,
                $"Đã đạt giới hạn {tenant.MaxSubTenants} công ty con của gói {TenantPlanTypes.GetLabel(tenant.Plan)}. " +
                "Vui lòng nâng cấp gói đăng ký để thêm công ty con mới."));

        var entity = new SubTenant
        {
            Id = Guid.NewGuid(),
            Name = name,
            Code = code,
            Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status.Trim(),
            InheritsFromTenant = request.InheritsFromTenant,
            OverrideConfig = request.OverrideConfig,
            ShortName = request.ShortName?.Trim(),
            TaxCode = request.TaxCode?.Trim(),
            ContactEmail = request.ContactEmail?.Trim(),
            ContactPhone = request.ContactPhone?.Trim(),
            Website = request.Website?.Trim(),
            Address = request.Address?.Trim(),
            LogoUrl = request.LogoUrl?.Trim(),
            Description = request.Description?.Trim(),
        };

        await repo.AddAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "sub_tenant.created",
            "sub_tenants",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["code"] = entity.Code,
                ["status"] = entity.Status,
            });

        return BaseResult<Guid>.Ok(entity.Id);
    }
}

public class UpdateSubTenantHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext,
    IAuditLogService audit)
    : IRequestHandler<UpdateSubTenantCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateSubTenantCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<SubTenant>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy công ty con"));

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Tên công ty con là bắt buộc"));

        var code = request.KeepCode ? entity.Code : request.Code?.Trim();
        if (string.IsNullOrWhiteSpace(code))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Mã công ty con là bắt buộc"));

        if (!request.KeepCode)
        {
            var duplicated = repo.GetFirstOrDefault(x => !x.IsDeleted && x.Id != request.Id && x.Code == code);
            if (duplicated is not null)
                return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Mã công ty con đã tồn tại"));
        }

        entity.Name = name;
        entity.Code = code;
        entity.Status = string.IsNullOrWhiteSpace(request.Status) ? entity.Status : request.Status.Trim();
        entity.InheritsFromTenant = request.InheritsFromTenant;
        entity.OverrideConfig = request.OverrideConfig ?? entity.OverrideConfig;
        entity.ShortName = request.ShortName?.Trim();
        entity.TaxCode = request.TaxCode?.Trim();
        entity.ContactEmail = request.ContactEmail?.Trim();
        entity.ContactPhone = request.ContactPhone?.Trim();
        entity.Website = request.Website?.Trim();
        entity.Address = request.Address?.Trim();
        entity.LogoUrl = request.LogoUrl?.Trim();
        entity.Description = request.Description?.Trim();

        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "sub_tenant.updated",
            "sub_tenants",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["code"] = entity.Code,
                ["status"] = entity.Status,
            });

        return BaseResult<bool>.Ok(true);
    }
}

public class DeleteSubTenantHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext,
    IAuditLogService audit)
    : IRequestHandler<DeleteSubTenantCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteSubTenantCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<SubTenant>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy công ty con"));

        var activeUsers = await uow.Repository<User>()
            .GetAllAsync(x => !x.IsDeleted && x.IsActive && x.SubTenantId == entity.Id, ct);
        if (activeUsers.Count > 0)
            return BaseResult<bool>.Failure(new Error(
                ErrorCode.BadRequest,
                $"Công ty con còn {activeUsers.Count} người dùng đang hoạt động. Hãy chuyển hoặc khoá người dùng trước khi xoá."));

        await repo.SoftDeleteAsync(entity, "system", ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "sub_tenant.deleted",
            "sub_tenants",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["code"] = entity.Code,
            });

        return BaseResult<bool>.Ok(true);
    }
}

internal static class SubTenantAccess
{
    internal static async Task<User?> ResolveCurrentUserAsync(IUserService userService)
    {
        var result = await userService.GetCurrentUserAsync();
        return result.Success ? result.Data : null;
    }

    internal static bool IsSubTenantAdmin(User? user)
        => user is not null
           && string.Equals(user.Role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase)
           && user.SubTenantId is not null;
}
