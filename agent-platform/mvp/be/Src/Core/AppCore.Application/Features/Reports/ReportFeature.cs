using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Reports;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Reports;

public record ReportShareDto
{
    public Guid Id { get; init; }
    public string FromDepartmentCode { get; init; } = null!;
    public string ToDepartmentCode { get; init; } = null!;
    public string Status { get; init; } = null!;
    public string? Message { get; init; }
    public string? SentByName { get; init; }
    public DateTimeOffset SentAtUtc { get; init; }
    public int SentVersion { get; init; }
    public string? ReviewedByName { get; init; }
    public DateTimeOffset? ReviewedAtUtc { get; init; }
    public string? ReviewNote { get; init; }
    public string? RejectReason { get; init; }

    public bool CanResend { get; init; }
}

public record ReportDto
{
    public Guid Id { get; init; }
    public Guid? SubTenantId { get; init; }
    public string DepartmentCode { get; init; } = null!;
    public string Title { get; init; } = null!;
    public string? Description { get; init; }
    public string? Period { get; init; }
    public string Status { get; init; } = null!;
    public string Source { get; init; } = null!;
    public int Version { get; init; }
    public string? CreatedByName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }

    public JsonElement? Content { get; init; }

    public List<ReportShareDto> Shares { get; init; } = [];

    public bool CanEdit { get; init; }

    public Guid? ReviewableShareId { get; init; }
}

public record GetReportsQuery : IRequest<PagedResponse<ReportDto>>
{
    public string Tab { get; set; } = ReportConstants.Tabs.All;

    public string? DepartmentCode { get; set; }

    public string? Status { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record GetReportByIdQuery : IRequest<BaseResult<ReportDto>>
{
    public Guid Id { get; set; }
}

public record CreateReportCommand : IRequest<BaseResult<ReportDto>>
{
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public string? Period { get; set; }

    public JsonElement? Content { get; set; }

    public string? DepartmentCode { get; set; }
}

public record UpdateReportCommand : IRequest<BaseResult<ReportDto>>
{
    public Guid Id { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public string? Period { get; set; }
    public JsonElement? Content { get; set; }
}

public record DeleteReportCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public record SendReportCommand : IRequest<BaseResult<ReportDto>>
{
    public Guid Id { get; set; }
    public List<string> ToDepartmentCodes { get; set; } = [];
    public string? Message { get; set; }
}

public record ApproveReportShareCommand : IRequest<BaseResult<ReportDto>>
{
    public Guid Id { get; set; }
    public Guid ShareId { get; set; }

    public string? Note { get; set; }
}

public record RejectReportShareCommand : IRequest<BaseResult<ReportDto>>
{
    public Guid Id { get; set; }
    public Guid ShareId { get; set; }

    public string? Reason { get; set; }
}

internal sealed record ReportAccess(bool IsAdmin, Guid? UserId, string? DepartmentCode, string DisplayName);

internal static class ReportAccessResolver
{
    internal static async Task<BaseResult<ReportAccess>> ResolveAsync(
        IUserService userService,
        IAuthenticatedUserService authenticatedUser)
    {
        var roles = await authenticatedUser.GetUserRoles();
        var isRealmAdmin = roles.Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);

        var meResult = await userService.GetCurrentUserAsync();
        var me = meResult.Success ? meResult.Data : null;

        var isAdmin = isRealmAdmin
                      || string.Equals(me?.Role, TenantLocalRoleTypes.TenantAdmin, StringComparison.OrdinalIgnoreCase)
                      || string.Equals(me?.Role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase);

        var userId = me?.Id ?? (Guid.TryParse(authenticatedUser.UserId, out var sub) ? sub : (Guid?)null);
        var displayName = !string.IsNullOrWhiteSpace(me?.FullName)
            ? me!.FullName
            : (string.IsNullOrWhiteSpace(authenticatedUser.UserName) ? "Người dùng" : authenticatedUser.UserName);

        return BaseResult<ReportAccess>.Ok(new ReportAccess(isAdmin, userId, me?.DepartmentCode, displayName));
    }
}

internal static class ReportMapper
{
    internal static JsonElement? ParseContent(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static ReportShareDto ToShareDto(ReportShare share, int reportVersion) => new()
    {
        Id = share.Id,
        FromDepartmentCode = share.FromDepartmentCode,
        ToDepartmentCode = share.ToDepartmentCode,
        Status = share.Status,
        Message = share.Message,
        SentByName = share.SentByName,
        SentAtUtc = share.SentAtUtc,
        SentVersion = share.SentVersion,
        ReviewedByName = share.ReviewedByName,
        ReviewedAtUtc = share.ReviewedAtUtc,
        ReviewNote = share.ReviewNote,
        RejectReason = share.RejectReason,
        CanResend = share.Status != ReportConstants.ShareStatuses.Pending
                    && reportVersion > share.SentVersion,
    };

    internal static ReportDto ToDto(Report report, IReadOnlyList<ReportShare> shares, ReportAccess access, bool includeContent)
    {
        var hasPending = shares.Any(s => s.Status == ReportConstants.ShareStatuses.Pending);
        var isOwnerDepartment = access.DepartmentCode is not null
                                && string.Equals(report.DepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase);
        var canEdit = (access.IsAdmin || isOwnerDepartment) && !hasPending;

        var reviewable = shares
            .Where(s => s.Status == ReportConstants.ShareStatuses.Pending)
            .Where(s => access.IsAdmin
                        || (access.DepartmentCode is not null
                            && string.Equals(s.ToDepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => s.SentAtUtc)
            .FirstOrDefault();

        return new ReportDto
        {
            Id = report.Id,
            SubTenantId = report.SubTenantId,
            DepartmentCode = report.DepartmentCode,
            Title = report.Title,
            Description = report.Description,
            Period = report.Period,
            Status = report.Status,
            Source = report.Source,
            Version = report.Version,
            CreatedByName = report.CreatedByName,
            CreatedAt = report.Created,
            UpdatedAt = report.LastModified,
            Content = includeContent ? ParseContent(report.ContentJson) : null,
            Shares = shares
                .OrderByDescending(s => s.SentAtUtc)
                .Select(s => ToShareDto(s, report.Version))
                .ToList(),
            CanEdit = canEdit,
            ReviewableShareId = reviewable?.Id,
        };
    }

    internal static string ComputeStatus(IReadOnlyList<ReportShare> shares)
    {
        if (shares.Any(s => s.Status == ReportConstants.ShareStatuses.Pending))
            return ReportConstants.Statuses.Pending;
        if (shares.Any(s => s.Status == ReportConstants.ShareStatuses.Rejected))
            return ReportConstants.Statuses.Rejected;
        return shares.Count > 0 ? ReportConstants.Statuses.Approved : ReportConstants.Statuses.Draft;
    }
}

internal static class ReportAudit
{
    internal const string ResourceType = "reports";

    internal static Task LogAsync(
        IAuditLogService audit,
        ITenantContext tenantContext,
        string action,
        Report report,
        Dictionary<string, object?> input)
        => audit.WriteAsync(action, ResourceType, report.Id.ToString(), "tenant", tenantContext.TenantId, input: input);

    internal static int BlockCount(string? contentJson)
    {
        var content = ReportMapper.ParseContent(contentJson);
        return content is { } parsed
               && parsed.TryGetProperty("blocks", out var blocks)
               && blocks.ValueKind == JsonValueKind.Array
            ? blocks.GetArrayLength()
            : 0;
    }
}

public class GetReportsHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetReportsQuery, PagedResponse<ReportDto>>
{
    public async Task<PagedResponse<ReportDto>> Handle(GetReportsQuery request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return PagedResponse<ReportDto>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var reportRepo = uow.Repository<Report>();
        var shareRepo = uow.Repository<ReportShare>();

        var query = reportRepo.GetQueryable(x => !x.IsDeleted);

        if (DepartmentEnums.Normalize(request.DepartmentCode) is { } departmentFilter)
            query = query.Where(x => x.DepartmentCode == departmentFilter);

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim().ToLowerInvariant();
            query = query.Where(x => x.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(x =>
                x.Title.ToLower().Contains(term)
                || (x.Description != null && x.Description.ToLower().Contains(term)));
        }

        var isInbox = string.Equals(request.Tab, ReportConstants.Tabs.Inbox, StringComparison.OrdinalIgnoreCase);
        if (isInbox)
        {
            if (access.IsAdmin)
            {
                var pendingReportIds = shareRepo
                    .GetQueryable(s => s.Status == ReportConstants.ShareStatuses.Pending)
                    .Select(s => s.ReportId);
                query = query.Where(x => pendingReportIds.Contains(x.Id));
            }
            else if (access.DepartmentCode is not null)
            {
                var dept = access.DepartmentCode;
                var pendingReportIds = shareRepo
                    .GetQueryable(s => s.Status == ReportConstants.ShareStatuses.Pending && s.ToDepartmentCode == dept)
                    .Select(s => s.ReportId);
                query = query.Where(x => pendingReportIds.Contains(x.Id));
            }
            else
            {
                query = query.Where(x => false);
            }
        }
        else if (!access.IsAdmin)
        {
            if (access.DepartmentCode is null)
            {
                query = query.Where(x => false);
            }
            else
            {
                var dept = access.DepartmentCode;
                var sharedToMyDepartment = shareRepo
                    .GetQueryable(s => s.ToDepartmentCode == dept)
                    .Select(s => s.ReportId);
                query = query.Where(x => x.DepartmentCode == dept || sharedToMyDepartment.Contains(x.Id));
            }
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.LastModified ?? x.Created)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var reportIds = items.Select(x => x.Id).ToList();
        var shares = reportIds.Count == 0
            ? (IReadOnlyList<ReportShare>)[]
            : (await shareRepo.GetAllAsync(s => reportIds.Contains(s.ReportId), ct)).ToList();

        return new PagedResponse<ReportDto>
        {
            Success = true,
            Data = items
                .Select(r => ReportMapper.ToDto(r, shares.Where(s => s.ReportId == r.Id).ToList(), access, includeContent: false))
                .ToList(),
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalItems = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
        };
    }
}

public class GetReportByIdHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetReportByIdQuery, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(GetReportByIdQuery request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return BaseResult<ReportDto>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        var report = await uow.Repository<Report>().GetByIdAsync(request.Id, ct);
        if (report is null || report.IsDeleted)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy báo cáo."));

        var shares = (await uow.Repository<ReportShare>().GetAllAsync(s => s.ReportId == report.Id, ct)).ToList();

        var canView = access.IsAdmin
                      || (access.DepartmentCode is not null
                          && (string.Equals(report.DepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase)
                              || shares.Any(s => string.Equals(s.ToDepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase))));
        if (!canView)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem báo cáo này."));

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, shares, access, includeContent: true));
    }
}

public class CreateReportHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<CreateReportCommand, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(CreateReportCommand request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return BaseResult<ReportDto>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        if (string.IsNullOrWhiteSpace(request.Title))
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Tên báo cáo không được để trống."));

        if (request.Title.Trim().Length > 200)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Tên báo cáo tối đa 200 ký tự."));

        var departmentCode = access.IsAdmin
            ? DepartmentEnums.Normalize(request.DepartmentCode) ?? access.DepartmentCode
            : access.DepartmentCode;

        if (DepartmentEnums.Normalize(departmentCode) is not { } ownerDepartment)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Tài khoản chưa được gán phòng ban — không thể tạo báo cáo."));

        var report = new Report
        {
            Id = Guid.NewGuid(),
            DepartmentCode = ownerDepartment,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Period = ReportConstants.Periods.Normalize(request.Period),
            Status = ReportConstants.Statuses.Draft,
            Source = ReportConstants.Sources.Manual,
            ContentJson = request.Content?.GetRawText(),
            Version = 1,
            CreatedByName = access.DisplayName,
        };

        await uow.Repository<Report>().AddAsync(report, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.created", report, new Dictionary<string, object?>
        {
            ["title"] = report.Title,
            ["departmentCode"] = report.DepartmentCode,
            ["source"] = report.Source,
            ["period"] = report.Period,
            ["version"] = report.Version,
            ["blocks"] = ReportAudit.BlockCount(report.ContentJson),
        });

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, [], access, includeContent: true));
    }
}

public class UpdateReportHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<UpdateReportCommand, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(UpdateReportCommand request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return BaseResult<ReportDto>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        if (string.IsNullOrWhiteSpace(request.Title))
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Tên báo cáo không được để trống."));

        var reportRepo = uow.Repository<Report>();
        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null || report.IsDeleted)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy báo cáo."));

        var isOwnerDepartment = access.DepartmentCode is not null
                                && string.Equals(report.DepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase);
        if (!access.IsAdmin && !isOwnerDepartment)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.AccessDenied, "Chỉ phòng ban sở hữu báo cáo mới được chỉnh sửa."));

        var shareRepo = uow.Repository<ReportShare>();
        var shares = (await shareRepo.GetAllAsync(s => s.ReportId == report.Id, ct)).ToList();
        if (shares.Any(s => s.Status == ReportConstants.ShareStatuses.Pending))
            return BaseResult<ReportDto>.Failure(new Error(
                ErrorCode.BadRequest,
                "Báo cáo đang chờ duyệt — không thể chỉnh sửa cho đến khi các phòng ban xử lý xong."));

        report.Title = request.Title.Trim();
        report.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        report.Period = ReportConstants.Periods.Normalize(request.Period);
        if (request.Content is not null)
            report.ContentJson = request.Content.Value.GetRawText();

        report.Version += 1;

        await reportRepo.UpdateAsync(report, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.updated", report, new Dictionary<string, object?>
        {
            ["title"] = report.Title,
            ["departmentCode"] = report.DepartmentCode,
            ["period"] = report.Period,
            ["version"] = report.Version,
            ["blocks"] = ReportAudit.BlockCount(report.ContentJson),
        });

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, shares, access, includeContent: true));
    }
}

public class DeleteReportHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<DeleteReportCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteReportCommand request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return BaseResult<bool>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        var reportRepo = uow.Repository<Report>();
        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null || report.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy báo cáo."));

        var isOwnerDepartment = access.DepartmentCode is not null
                                && string.Equals(report.DepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase);
        if (!access.IsAdmin && !isOwnerDepartment)
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Chỉ phòng ban sở hữu báo cáo mới được xóa."));

        var shares = (await uow.Repository<ReportShare>().GetAllAsync(s => s.ReportId == report.Id, ct)).ToList();
        if (shares.Any(s => s.Status == ReportConstants.ShareStatuses.Pending))
            return BaseResult<bool>.Failure(new Error(
                ErrorCode.BadRequest,
                "Báo cáo đang chờ duyệt — không thể xóa."));

        await reportRepo.SoftDeleteAsync(report, authenticatedUser.UserName, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.deleted", report, new Dictionary<string, object?>
        {
            ["title"] = report.Title,
            ["departmentCode"] = report.DepartmentCode,
            ["status"] = report.Status,
            ["version"] = report.Version,
        });

        return BaseResult<bool>.Ok(true);
    }
}

public class SendReportHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<SendReportCommand, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(SendReportCommand request, CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return BaseResult<ReportDto>.Failure(
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        var reportRepo = uow.Repository<Report>();
        var report = await reportRepo.GetByIdAsync(request.Id, ct);
        if (report is null || report.IsDeleted)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy báo cáo."));

        var isOwnerDepartment = access.DepartmentCode is not null
                                && string.Equals(report.DepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase);
        if (!access.IsAdmin && !isOwnerDepartment)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.AccessDenied, "Chỉ phòng ban sở hữu báo cáo mới được gửi duyệt."));

        var targets = request.ToDepartmentCodes
            .Select(DepartmentEnums.Normalize)
            .Where(c => c is not null)
            .Select(c => c!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (targets.Count == 0)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Chọn ít nhất một phòng ban nhận báo cáo."));

        if (targets.Any(t => string.Equals(t, report.DepartmentCode, StringComparison.OrdinalIgnoreCase)))
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Không thể gửi báo cáo cho chính phòng ban sở hữu."));

        var shareRepo = uow.Repository<ReportShare>();
        var shares = (await shareRepo.GetAllAsync(s => s.ReportId == report.Id, ct)).ToList();

        if (shares.Any(s => s.Status == ReportConstants.ShareStatuses.Pending))
            return BaseResult<ReportDto>.Failure(new Error(
                ErrorCode.BadRequest,
                "Báo cáo đang chờ duyệt — vui lòng chờ kết quả trước khi gửi tiếp."));

        foreach (var target in targets)
        {
            var latest = shares
                .Where(s => string.Equals(s.ToDepartmentCode, target, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.SentAtUtc)
                .FirstOrDefault();
            if (latest is null) continue;

            if (latest.Status == ReportConstants.ShareStatuses.Rejected && report.Version <= latest.SentVersion)
                return BaseResult<ReportDto>.Failure(new Error(
                    ErrorCode.BadRequest,
                    $"Báo cáo đã bị {DepartmentEnums.GetLabel(target) ?? target} từ chối — vui lòng chỉnh sửa nội dung trước khi gửi lại."));

            if (latest.Status == ReportConstants.ShareStatuses.Approved && report.Version <= latest.SentVersion)
                return BaseResult<ReportDto>.Failure(new Error(
                    ErrorCode.BadRequest,
                    $"Nội dung chưa thay đổi kể từ lượt gửi đã được {DepartmentEnums.GetLabel(target) ?? target} duyệt — không có gì mới để gửi lại."));
        }

        var now = DateTimeOffset.UtcNow;
        var newShares = targets.Select(target => new ReportShare
        {
            Id = Guid.NewGuid(),
            ReportId = report.Id,
            FromDepartmentCode = report.DepartmentCode,
            ToDepartmentCode = target,
            Status = ReportConstants.ShareStatuses.Pending,
            Message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(),
            SentByName = access.DisplayName,
            SentAtUtc = now,
            SentVersion = report.Version,
        }).ToList();

        await shareRepo.AddRangeAsync(newShares, ct);
        shares.AddRange(newShares);

        report.Status = ReportMapper.ComputeStatus(shares);
        await reportRepo.UpdateAsync(report, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.sent", report, new Dictionary<string, object?>
        {
            ["fromDepartmentCode"] = report.DepartmentCode,
            ["toDepartmentCodes"] = targets.ToArray(),
            ["message"] = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(),
            ["version"] = report.Version,
        });

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, shares, access, includeContent: true));
    }
}

public class ApproveReportShareHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<ApproveReportShareCommand, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(ApproveReportShareCommand request, CancellationToken ct)
    {
        var (report, share, shares, access, error) = await ReportReviewSupport.LoadAsync(
            uow, userService, authenticatedUser, request.Id, request.ShareId, ct);
        if (error is not null)
            return BaseResult<ReportDto>.Failure(error);

        if (share!.Status != ReportConstants.ShareStatuses.Pending)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Lượt gửi này đã được xử lý."));

        share.Status = ReportConstants.ShareStatuses.Approved;
        share.ReviewedByName = access!.DisplayName;
        share.ReviewedByUserId = access.UserId;
        share.ReviewedAtUtc = DateTimeOffset.UtcNow;
        share.ReviewNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        share.RejectReason = null;

        report!.Status = ReportMapper.ComputeStatus(shares!);
        await uow.Repository<ReportShare>().UpdateAsync(share, ct);
        await uow.Repository<Report>().UpdateAsync(report, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.approved", report, new Dictionary<string, object?>
        {
            ["shareId"] = share.Id.ToString(),
            ["toDepartmentCode"] = share.ToDepartmentCode,
            ["version"] = share.SentVersion,
            ["note"] = share.ReviewNote,
        });

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, shares!, access, includeContent: true));
    }
}

public class RejectReportShareHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<RejectReportShareCommand, BaseResult<ReportDto>>
{
    public async Task<BaseResult<ReportDto>> Handle(RejectReportShareCommand request, CancellationToken ct)
    {
        var (report, share, shares, access, error) = await ReportReviewSupport.LoadAsync(
            uow, userService, authenticatedUser, request.Id, request.ShareId, ct);
        if (error is not null)
            return BaseResult<ReportDto>.Failure(error);

        if (share!.Status != ReportConstants.ShareStatuses.Pending)
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Lượt gửi này đã được xử lý."));

        if (string.IsNullOrWhiteSpace(request.Reason))
            return BaseResult<ReportDto>.Failure(new Error(ErrorCode.BadRequest, "Vui lòng nhập lý do từ chối."));

        share.Status = ReportConstants.ShareStatuses.Rejected;
        share.ReviewedByName = access!.DisplayName;
        share.ReviewedByUserId = access.UserId;
        share.ReviewedAtUtc = DateTimeOffset.UtcNow;
        share.RejectReason = request.Reason.Trim();
        share.ReviewNote = null;

        report!.Status = ReportMapper.ComputeStatus(shares!);
        await uow.Repository<ReportShare>().UpdateAsync(share, ct);
        await uow.Repository<Report>().UpdateAsync(report, ct);
        await uow.SaveChangesAsync();

        await ReportAudit.LogAsync(audit, tenantContext, "report.rejected", report, new Dictionary<string, object?>
        {
            ["shareId"] = share.Id.ToString(),
            ["toDepartmentCode"] = share.ToDepartmentCode,
            ["version"] = share.SentVersion,
            ["reason"] = share.RejectReason,
        });

        return BaseResult<ReportDto>.Ok(ReportMapper.ToDto(report, shares!, access, includeContent: true));
    }
}

internal static class ReportReviewSupport
{
    internal static async Task<(Report? Report, ReportShare? Share, List<ReportShare>? Shares, ReportAccess? Access, Error? Error)>
        LoadAsync(
            IApplicationUnitOfWork uow,
            IUserService userService,
            IAuthenticatedUserService authenticatedUser,
            Guid reportId,
            Guid shareId,
            CancellationToken ct)
    {
        var accessResult = await ReportAccessResolver.ResolveAsync(userService, authenticatedUser);
        if (!accessResult.Success || accessResult.Data is null)
            return (null, null, null, null,
                accessResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.AccessDenied, "Không xác định được quyền truy cập."));
        var access = accessResult.Data;

        var report = await uow.Repository<Report>().GetByIdAsync(reportId, ct);
        if (report is null || report.IsDeleted)
            return (null, null, null, access, new Error(ErrorCode.NotFound, "Không tìm thấy báo cáo."));

        var shares = (await uow.Repository<ReportShare>().GetAllAsync(s => s.ReportId == report.Id, ct)).ToList();
        var share = shares.FirstOrDefault(s => s.Id == shareId);
        if (share is null)
            return (null, null, null, access, new Error(ErrorCode.NotFound, "Không tìm thấy lượt gửi."));

        var canReview = access.IsAdmin
                        || (access.DepartmentCode is not null
                            && string.Equals(share.ToDepartmentCode, access.DepartmentCode, StringComparison.OrdinalIgnoreCase));
        if (!canReview)
            return (null, null, null, access, new Error(ErrorCode.AccessDenied, "Chỉ phòng ban nhận báo cáo mới được duyệt/từ chối."));

        return (report, share, shares, access, null);
    }
}

public static class ReportAiFactory
{
    private static readonly Regex IntentPattern = new(
        @"\b(tao|lap|viet|xuat|soan)\b[^.!?]{0,40}\bbao cao\b|\bbao cao\b[^.!?]{0,40}\b(tao|lap|viet|xuat|soan|giup)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex PolitePrefix = new(
        @"^(hãy|hay|giúp|giup|giùm|gium|cho tôi|cho toi|vui lòng|vui long|làm ơn|lam on|tạo|tao|lập|lap|viết|viet|xuất|xuat|soạn|soan)\s+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsReportRequest(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        var normalized = StringHelper.RemoveVietnameseDiacritics(message).ToLowerInvariant();
        return IntentPattern.IsMatch(normalized);
    }

    public static string BuildTitle(string message)
    {
        var title = message.Trim();
        for (var i = 0; i < 4 && PolitePrefix.IsMatch(title); i++)
            title = PolitePrefix.Replace(title, string.Empty, 1).Trim();

        if (title.Length == 0) title = "Báo cáo từ trợ lý AI";
        if (char.IsLower(title[0]))
            title = char.ToUpper(title[0]) + title[1..];

        return title.Length <= 160 ? title : title[..157] + "...";
    }

    public static string ResolveDepartmentCode(string? scopeDepartmentCode, string? profileDepartmentCode)
        => DepartmentEnums.Normalize(scopeDepartmentCode)
           ?? DepartmentEnums.Normalize(profileDepartmentCode)
           ?? ReportConstants.DefaultAiDepartmentCode;

    public static string BuildContentJson(string? snapshotJson, string assistantContent)
    {
        var blocks = new List<object?>();

        JsonElement data = default;
        var parsed = false;
        try
        {
            if (!string.IsNullOrWhiteSpace(snapshotJson))
            {
                using var doc = JsonDocument.Parse(snapshotJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("data", out var dataElement)
                    && dataElement.ValueKind == JsonValueKind.Object)
                {
                    data = dataElement.Clone();
                    parsed = true;
                }
            }
        }
        catch (JsonException)
        {
            parsed = false;
        }

        if (parsed && data.TryGetProperty("kpis", out var kpis) && kpis.ValueKind == JsonValueKind.Object)
        {
            var items = new List<object>();
            AddKpi(items, kpis, "revenue", "Doanh thu", "money", "revenueChange");
            AddKpi(items, kpis, "profit", "Lợi nhuận", "money", "profitChange");
            AddKpi(items, kpis, "gmv", "GMV", "money", "gmvChange");
            AddKpi(items, kpis, "orders", "Đơn hàng", "number", "ordersChange");
            AddKpi(items, kpis, "aov", "Giá trị đơn TB", "money", "aovChange");
            AddKpi(items, kpis, "roas", "ROAS", "number", "roasChange");
            if (items.Count > 0)
                blocks.Add(new { id = NewBlockId(), type = "kpi", title = "Chỉ số tổng quan", items });
        }

        if (!string.IsNullOrWhiteSpace(assistantContent))
            blocks.Add(new
            {
                id = NewBlockId(),
                type = "text",
                title = "Phân tích & đề xuất (AI)",
                content = assistantContent.Trim().Length <= 8000 ? assistantContent.Trim() : assistantContent.Trim()[..8000],
            });

        if (parsed && data.TryGetProperty("topProducts", out var topProducts) && topProducts.ValueKind == JsonValueKind.Array)
        {
            var rows = topProducts.EnumerateArray().Take(5).Select(p => (object)new
            {
                name = GetString(p, "name"),
                revenue = GetDecimal(p, "revenue"),
                orders = GetInt(p, "orders"),
                trend = GetDecimal(p, "trend"),
            }).ToList();
            if (rows.Count > 0)
                blocks.Add(new
                {
                    id = NewBlockId(),
                    type = "table",
                    source = "topProducts",
                    title = "Top sản phẩm",
                    columns = new object[]
                    {
                        new { key = "name", label = "Sản phẩm", format = "text" },
                        new { key = "revenue", label = "Doanh thu", format = "money" },
                        new { key = "orders", label = "Đơn hàng", format = "number" },
                        new { key = "trend", label = "Xu hướng", format = "percent" },
                    },
                    rows,
                });
        }

        if (parsed && data.TryGetProperty("campaigns", out var campaigns) && campaigns.ValueKind == JsonValueKind.Array)
        {
            var rows = campaigns.EnumerateArray().Take(5).Select(c => (object)new
            {
                name = GetString(c, "name"),
                gmv = GetDecimal(c, "gmv"),
                roas = GetDecimal(c, "roas"),
                profit = GetDecimal(c, "profit"),
            }).ToList();
            if (rows.Count > 0)
                blocks.Add(new
                {
                    id = NewBlockId(),
                    type = "table",
                    source = "campaigns",
                    title = "Chiến dịch",
                    columns = new object[]
                    {
                        new { key = "name", label = "Chiến dịch", format = "text" },
                        new { key = "gmv", label = "GMV", format = "money" },
                        new { key = "roas", label = "ROAS", format = "number" },
                        new { key = "profit", label = "Lợi nhuận", format = "money" },
                    },
                    rows,
                });
        }

        if (blocks.Count == 0)
            blocks.Add(new
            {
                id = NewBlockId(),
                type = "text",
                title = "Nội dung",
                content = string.IsNullOrWhiteSpace(assistantContent) ? "Báo cáo được tạo từ trợ lý AI." : assistantContent.Trim(),
            });

        return JsonSerializer.Serialize(new { blocks });
    }

    private static string NewBlockId() => Guid.NewGuid().ToString("N")[..8];

    private static void AddKpi(List<object> items, JsonElement kpis, string key, string label, string format, string changeKey)
    {
        if (!TryGetProperty(kpis, key, out var value) || value.ValueKind != JsonValueKind.Number) return;
        var change = TryGetProperty(kpis, changeKey, out var changeElement) && changeElement.ValueKind == JsonValueKind.Number
            ? changeElement.GetDecimal()
            : (decimal?)null;
        items.Add(new { key, label, value = value.GetDecimal(), change, format });
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value)) return true;
        var pascal = char.ToUpperInvariant(name[0]) + name[1..];
        return element.TryGetProperty(pascal, out value);
    }

    private static string? GetString(JsonElement element, string name)
        => TryGetProperty(element, name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static decimal GetDecimal(JsonElement element, string name)
        => TryGetProperty(element, name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : 0m;

    private static int GetInt(JsonElement element, string name)
        => TryGetProperty(element, name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;
}
