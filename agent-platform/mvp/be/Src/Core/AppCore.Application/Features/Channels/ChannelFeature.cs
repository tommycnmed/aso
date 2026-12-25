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

namespace AppCore.Application.Features.Channels;

public record ChannelDto
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string ChannelType { get; set; } = null!;
    public string Name { get; set; } = null!;
    public Dictionary<string, object?> Config { get; set; } = new();
    public string Status { get; set; } = null!;
    public DateTimeOffset Created { get; set; }
}

public record GetChannelsQuery : IRequest<PagedResponse<ChannelDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record GetChannelByIdQuery : IRequest<BaseResult<ChannelDto>>
{
    public Guid Id { get; set; }
}

public record CreateChannelCommand : IRequest<BaseResult<Guid>>
{
    public Guid? SubTenantId { get; set; }
    public string ChannelType { get; set; } = null!;
    public string Name { get; set; } = null!;
    public Dictionary<string, object?> Config { get; set; } = new();
    public string Status { get; set; } = "active";
}

public record UpdateChannelCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string ChannelType { get; set; } = null!;
    public string Name { get; set; } = null!;
    public Dictionary<string, object?> Config { get; set; } = new();
    public string Status { get; set; } = null!;
}

public record DeleteChannelCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public class GetChannelsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetChannelsQuery, PagedResponse<ChannelDto>>
{
    public async Task<PagedResponse<ChannelDto>> Handle(GetChannelsQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Channel>();
        var query = repo.GetQueryable(x => !x.IsDeleted);

        return await PagingHelper.ToPagedResponseAsync<Channel, ChannelDto>(
            query, q => q.OrderBy(x => x.Name), request.PageNumber, request.PageSize, ct);
    }
}

public class GetChannelByIdHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetChannelByIdQuery, BaseResult<ChannelDto>>
{
    public async Task<BaseResult<ChannelDto>> Handle(GetChannelByIdQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Channel>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ChannelDto>.Failure(new Error(ErrorCode.NotFound, "Channel not found"));
        return BaseResult<ChannelDto>.Ok(entity.Adapt<ChannelDto>());
    }
}

public class CreateChannelHandler(IApplicationUnitOfWork uow) : IRequestHandler<CreateChannelCommand, BaseResult<Guid>>
{
    public async Task<BaseResult<Guid>> Handle(CreateChannelCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Channel>();
        var entity = new Channel
        {
            Id = Guid.NewGuid(),
            SubTenantId = request.SubTenantId,
            ChannelType = request.ChannelType,
            Name = request.Name,
            Config = request.Config,
            Status = request.Status
        };

        await repo.AddAsync(entity, ct);
        await uow.SaveChangesAsync();
        return BaseResult<Guid>.Ok(entity.Id);
    }
}

public class UpdateChannelHandler(IApplicationUnitOfWork uow) : IRequestHandler<UpdateChannelCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateChannelCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Channel>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Channel not found"));

        entity.SubTenantId = request.SubTenantId;
        entity.ChannelType = request.ChannelType;
        entity.Name = request.Name;
        entity.Config = request.Config ?? entity.Config;
        entity.Status = request.Status;

        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }
}

public class DeleteChannelHandler(IApplicationUnitOfWork uow) : IRequestHandler<DeleteChannelCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteChannelCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Channel>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Channel not found"));

        await repo.SoftDeleteAsync(entity, "system", ct);
        await uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }
}
