using System;

namespace AppCore.Application.Features.Users;

public record CreatedUserDto
{
    public Guid Id { get; set; }
    public string Email { get; set; } = null!;
    public string? Username { get; set; }
    public string? TemporaryPassword { get; set; }
    public bool InviteEmailSent { get; set; }
    public bool AccountAlreadyExisted { get; set; }
}
