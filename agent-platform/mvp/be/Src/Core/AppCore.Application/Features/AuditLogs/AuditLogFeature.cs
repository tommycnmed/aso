using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using Mapster;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.AuditLogs;

public record AuditLogDto
{
    public Guid Id { get; set; }
    public string? TenantId { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Plane { get; set; } = "tenant";
    public string ActorType { get; set; } = "user";
    public string ActorId { get; set; } = null!;
    public string? ActorName { get; set; }
    public string Action { get; set; } = null!;
    public string? ResourceType { get; set; }
    public string? ResourceId { get; set; }
    public string? RequestId { get; set; }
    public string Result { get; set; } = "success";
    public string? ErrorMessage { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public record AuditLogDetailDto
{
    public Guid Id { get; set; }
    public string? TenantId { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Plane { get; set; } = "tenant";
    public string ActorType { get; set; } = "user";
    public string ActorId { get; set; } = null!;
    public string? ActorName { get; set; }
    public string Action { get; set; } = null!;
    public string? ResourceType { get; set; }
    public string? ResourceId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? RequestId { get; set; }
    public string? CorrelationId { get; set; }
    public Dictionary<string, object?>? InputData { get; set; }
    public Dictionary<string, object?>? OutputData { get; set; }
    public Dictionary<string, object?>? Changes { get; set; }
    public string Result { get; set; } = "success";
    public string? ErrorMessage { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset Created { get; set; }
}

public record GetAuditLogsQuery : IRequest<PagedResponse<AuditLogDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Plane { get; set; }
    public string? TenantId { get; set; }
    public string? ActorType { get; set; }
    public string? Action { get; set; }
    public string? Result { get; set; }
    public string? Search { get; set; }
}

public record GetAuditLogByIdQuery : IRequest<BaseResult<AuditLogDetailDto>>
{
    public Guid Id { get; set; }
}

public class GetAuditLogsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAuditLogsQuery, PagedResponse<AuditLogDto>>
{
    public async Task<PagedResponse<AuditLogDto>> Handle(GetAuditLogsQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<AuditLog>();

        var query = repo.GetQueryable();

        if (!string.IsNullOrWhiteSpace(request.Plane))
            query = query.Where(x => x.Plane == request.Plane);
        if (!string.IsNullOrWhiteSpace(request.TenantId))
            query = query.Where(x => x.TenantId == request.TenantId);
        if (!string.IsNullOrWhiteSpace(request.ActorType))
            query = query.Where(x => x.ActorType == request.ActorType);
        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(x => x.Action == request.Action);
        if (!string.IsNullOrWhiteSpace(request.Result))
            query = query.Where(x => x.Result == request.Result);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search;
            query = query.Where(x =>
                (x.ActorName != null && x.ActorName.Contains(term))
                || (x.ResourceType != null && x.ResourceType.Contains(term))
                || x.Action.Contains(term));
        }

        return await PagingHelper.ToPagedResponseAsync<AuditLog, AuditLogDto>(
            query, q => q.OrderByDescending(x => x.OccurredAt), request.PageNumber, request.PageSize, ct);
    }
}

public class GetAuditLogByIdHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAuditLogByIdQuery, BaseResult<AuditLogDetailDto>>
{
    public async Task<BaseResult<AuditLogDetailDto>> Handle(GetAuditLogByIdQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<AuditLog>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null)
            return BaseResult<AuditLogDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy bản ghi audit"));
        return BaseResult<AuditLogDetailDto>.Ok(entity.Adapt<AuditLogDetailDto>());
    }
}