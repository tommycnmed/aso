using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using Mapster;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Roles;

public record RoleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public DateTimeOffset Created { get; set; }
}

public record GetRolesQuery : IRequest<PagedResponse<RoleDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record GetRoleByIdQuery : IRequest<BaseResult<RoleDto>>
{
    public Guid Id { get; set; }
}

public record CreateRoleCommand : IRequest<BaseResult<Guid>>
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
}

public record UpdateRoleCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
}

public record DeleteRoleCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public class GetRolesHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetRolesQuery, PagedResponse<RoleDto>>
{
    public Task<PagedResponse<RoleDto>> Handle(GetRolesQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Role>();
        return repo.GetPagedListAsync<RoleDto>(
            filter: x => !x.IsDeleted,
            orderBy: q => q.OrderBy(x => x.Name),
            pageIndex: request.PageNumber,
            pageSize: request.PageSize,
            cancellationToken: ct);
    }
}

public class GetRoleByIdHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetRoleByIdQuery, BaseResult<RoleDto>>
{
    public async Task<BaseResult<RoleDto>> Handle(GetRoleByIdQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Role>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<RoleDto>.Failure(new Error(ErrorCode.NotFound, "Role not found"));
        return BaseResult<RoleDto>.Ok(entity.Adapt<RoleDto>());
    }
}

public class CreateRoleHandler(IApplicationUnitOfWork uow) : IRequestHandler<CreateRoleCommand, BaseResult<Guid>>
{
    public async Task<BaseResult<Guid>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Role>();
        var entity = new Role
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            IsSystem = false
        };

        await repo.AddAsync(entity, ct);
        await uow.SaveChangesAsync();
        return BaseResult<Guid>.Ok(entity.Id);
    }
}

public class UpdateRoleHandler(IApplicationUnitOfWork uow) : IRequestHandler<UpdateRoleCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateRoleCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Role>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Role not found"));

        entity.Name = request.Name;
        entity.Description = request.Description;

        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }
}

public class DeleteRoleHandler(IApplicationUnitOfWork uow) : IRequestHandler<DeleteRoleCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteRoleCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Role>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Role not found"));
        if (entity.IsSystem)
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Cannot delete system role"));

        await repo.SoftDeleteAsync(entity, "system", ct);
        await uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }
}
