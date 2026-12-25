using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record ModelRefreshRunDto
{
    public Guid Id { get; init; }
    public Guid ModelId { get; init; }
    public int Version { get; init; }
    public string Trigger { get; init; } = null!;
    public string Status { get; init; } = null!;
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
    public long? RowsWritten { get; init; }
    public long? CastErrors { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed record RefreshDataModelCommand(Guid Id) : IRequest<BaseResult<ModelRefreshRunDto>>;

public sealed record GetModelRefreshRunsQuery(Guid ModelId, int Limit = 20) : IRequest<BaseResult<List<ModelRefreshRunDto>>>;

public sealed record UpdateModelStorageCommand : IRequest<BaseResult<DataModelDetailDto>>
{
    public Guid Id { get; set; }
    public string StorageMode { get; init; } = StorageModes.Virtual;
    public string? RefreshPolicyJson { get; init; }
}

public sealed class RefreshDataModelHandler(IModelMaterializer materializer, IApplicationUnitOfWork uow)
    : IRequestHandler<RefreshDataModelCommand, BaseResult<ModelRefreshRunDto>>
{
    public async Task<BaseResult<ModelRefreshRunDto>> Handle(RefreshDataModelCommand request, CancellationToken ct)
    {
        var model = await uow.Repository<DataModel>()
            .GetQueryable(x => x.Id == request.Id && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<ModelRefreshRunDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.IsSystem)
            return BaseResult<ModelRefreshRunDto>.Failure(new Error(ErrorCode.Forbidden,
                "Model hệ thống đọc trực tiếp bảng nguồn — không cần làm mới."));

        var result = await materializer.RefreshAsync(request.Id, "manual", ct);
        if (!result.Success)
            return BaseResult<ModelRefreshRunDto>.Failure(result.Errors!);

        var outcome = result.Data!;
        var run = await uow.Repository<ModelRefreshRun>()
            .GetQueryable(x => x.Id == outcome.RunId && !x.IsDeleted)
            .Select(x => new ModelRefreshRunDto
            {
                Id = x.Id,
                ModelId = x.ModelId,
                Version = x.Version,
                Trigger = x.Trigger,
                Status = x.Status,
                StartedAt = x.StartedAt,
                FinishedAt = x.FinishedAt,
                RowsWritten = x.RowsWritten,
                CastErrors = x.CastErrors,
                ErrorMessage = x.ErrorMessage,
            })
            .FirstOrDefaultAsync(ct);
        return run is null
            ? BaseResult<ModelRefreshRunDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy lần làm mới vừa chạy."))
            : BaseResult<ModelRefreshRunDto>.Ok(run);
    }
}

public sealed class GetModelRefreshRunsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetModelRefreshRunsQuery, BaseResult<List<ModelRefreshRunDto>>>
{
    public async Task<BaseResult<List<ModelRefreshRunDto>>> Handle(GetModelRefreshRunsQuery request, CancellationToken ct)
    {
        var limit = Math.Clamp(request.Limit, 1, 100);
        var runs = await uow.Repository<ModelRefreshRun>()
            .GetQueryable(x => x.ModelId == request.ModelId && !x.IsDeleted)
            .OrderByDescending(x => x.StartedAt)
            .Take(limit)
            .Select(x => new ModelRefreshRunDto
            {
                Id = x.Id,
                ModelId = x.ModelId,
                Version = x.Version,
                Trigger = x.Trigger,
                Status = x.Status,
                StartedAt = x.StartedAt,
                FinishedAt = x.FinishedAt,
                RowsWritten = x.RowsWritten,
                CastErrors = x.CastErrors,
                ErrorMessage = x.ErrorMessage,
            })
            .ToListAsync(ct);
        return BaseResult<List<ModelRefreshRunDto>>.Ok(runs);
    }
}

public sealed class UpdateModelStorageHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<UpdateModelStorageCommand, BaseResult<DataModelDetailDto>>
{
    public async Task<BaseResult<DataModelDetailDto>> Handle(UpdateModelStorageCommand request, CancellationToken ct)
    {
        var mode = request.StorageMode?.Trim().ToLowerInvariant();
        if (mode is not (StorageModes.Virtual or StorageModes.Materialized))
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid,
                "storageMode chỉ nhận 'virtual' hoặc 'materialized'.", "storageMode"));

        var policyError = ModelRefreshSchedule.Validate(request.RefreshPolicyJson);
        if (policyError is not null)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, policyError, "refreshPolicyJson"));

        var repo = uow.Repository<DataModel>();
        var model = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.IsSystem)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.Forbidden, "Model hệ thống chỉ đọc."));

        model.StorageMode = mode;
        model.RefreshPolicyJson = string.IsNullOrWhiteSpace(request.RefreshPolicyJson) ? null : request.RefreshPolicyJson;
        model.PhysicalTable = null;
        await repo.UpdateAsync(model, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DataModelDetailDto>.Ok(await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct));
    }
}
