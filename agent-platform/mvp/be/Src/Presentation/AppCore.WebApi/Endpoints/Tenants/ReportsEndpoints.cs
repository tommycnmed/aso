using AppCore.Application.Features.Reports;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class ReportsEndpoints : EndpointGroupBase
{
    public override string GroupName => "reports";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapDelete(Delete, "{id:guid}");
        builder.MapPost(Send, "{id:guid}/shares");
        builder.MapPost(ApproveShare, "{id:guid}/shares/{shareId:guid}/approve");
        builder.MapPost(RejectShare, "{id:guid}/shares/{shareId:guid}/reject");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<PagedResponse<ReportDto>> List(
        IMediator mediator,
        string? tab = null,
        string? departmentCode = null,
        string? status = null,
        string? search = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => await mediator.Send<GetReportsQuery, PagedResponse<ReportDto>>(new GetReportsQuery
        {
            Tab = string.IsNullOrWhiteSpace(tab) ? "all" : tab!,
            DepartmentCode = departmentCode,
            Status = status,
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> GetById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetReportByIdQuery, BaseResult<ReportDto>>(new GetReportByIdQuery { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> Create(IMediator mediator, CreateReportCommand command, CancellationToken ct = default)
        => await mediator.Send<CreateReportCommand, BaseResult<ReportDto>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> Update(
        IMediator mediator,
        Guid id,
        UpdateReportCommand command,
        CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<UpdateReportCommand, BaseResult<ReportDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<bool>> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteReportCommand, BaseResult<bool>>(new DeleteReportCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> Send(
        IMediator mediator,
        Guid id,
        SendReportCommand command,
        CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<SendReportCommand, BaseResult<ReportDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> ApproveShare(
        IMediator mediator,
        Guid id,
        Guid shareId,
        ReviewShareRequest request,
        CancellationToken ct = default)
        => await mediator.Send<ApproveReportShareCommand, BaseResult<ReportDto>>(
            new ApproveReportShareCommand { Id = id, ShareId = shareId, Note = request.Note }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<ReportDto>> RejectShare(
        IMediator mediator,
        Guid id,
        Guid shareId,
        ReviewShareRequest request,
        CancellationToken ct = default)
        => await mediator.Send<RejectReportShareCommand, BaseResult<ReportDto>>(
            new RejectReportShareCommand { Id = id, ShareId = shareId, Reason = request.Reason }, ct);

    public record ReviewShareRequest
    {
        public string? Note { get; set; }

        public string? Reason { get; set; }
    }
}
