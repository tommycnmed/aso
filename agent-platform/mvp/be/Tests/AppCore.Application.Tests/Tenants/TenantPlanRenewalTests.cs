using AppCore.Domain.Constants;

namespace AppCore.Application.Tests.Tenants;

public class TenantPlanRenewalTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 13, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Same_plan_still_active_extends_from_current_expiry()
    {
        var current = Now.AddDays(10);

        var result = TenantPlanTypes.GetRenewedExpiresAt("Pilot", current, "Pilot", 1, Now);

        Assert.Equal(current.AddDays(30), result);
    }

    [Fact]
    public void Expired_plan_extends_from_now()
    {
        var result = TenantPlanTypes.GetRenewedExpiresAt("Pilot", Now.AddDays(-5), "Pilot", 1, Now);

        Assert.Equal(Now.AddDays(30), result);
    }

    [Fact]
    public void Changing_plan_starts_from_now_even_if_old_plan_still_active()
    {
        var result = TenantPlanTypes.GetRenewedExpiresAt("Trial", Now.AddDays(2), "Enterprise", 1, Now);

        Assert.Equal(Now.AddYears(1), result);
    }

    [Fact]
    public void Multiple_periods_are_added_one_after_another()
    {
        var current = Now.AddDays(1);

        var result = TenantPlanTypes.GetRenewedExpiresAt("Professional", current, "professional", 4, Now);

        Assert.Equal(current.AddMonths(3).AddMonths(3).AddMonths(3).AddMonths(3), result);
    }

    [Fact]
    public void Plan_without_expiry_is_null()
    {
        Assert.Null(TenantPlanTypes.GetRenewedExpiresAt("Pilot", Now.AddDays(3), "Free", 1, Now));
    }

    [Fact]
    public void Periods_below_one_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TenantPlanTypes.GetRenewedExpiresAt("Pilot", null, "Pilot", 0, Now));
    }
}
