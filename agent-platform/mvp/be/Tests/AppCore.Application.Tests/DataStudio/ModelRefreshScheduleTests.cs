using AppCore.Application.Features.DataStudio.Models;

namespace AppCore.Application.Tests.DataStudio;

public class ModelRefreshScheduleTests
{
    private static DateTimeOffset At(int hour, int minute) => new(2026, 10, 21, hour, minute, 0, TimeSpan.FromHours(7));

    [Fact]
    public void Interval_den_han_khi_chua_tung_lam_moi_hoac_da_qua_khoang()
    {
        var policy = new ModelRefreshPolicy { IntervalMinutes = 60 };
        Assert.True(ModelRefreshSchedule.IsDue(policy, null, At(10, 0)));
        Assert.False(ModelRefreshSchedule.IsDue(policy, At(9, 30), At(10, 0)));
        Assert.True(ModelRefreshSchedule.IsDue(policy, At(9, 0), At(10, 0)));
    }

    [Fact]
    public void Cron_moi_gio_dung_phut_0()
    {
        Assert.True(ModelRefreshSchedule.CronMatches("0 * * * *", At(10, 0)));
        Assert.False(ModelRefreshSchedule.CronMatches("0 * * * *", At(10, 1)));

        var policy = new ModelRefreshPolicy { Cron = "0 * * * *" };
        Assert.True(ModelRefreshSchedule.IsDue(policy, At(9, 0), At(10, 0)));
        Assert.False(ModelRefreshSchedule.IsDue(policy, At(10, 0), At(10, 0)));
        Assert.False(ModelRefreshSchedule.IsDue(policy, At(9, 0), At(10, 5)));
    }

    [Fact]
    public void Cron_ho_tro_buoc_khoang_va_danh_sach()
    {
        Assert.True(ModelRefreshSchedule.CronMatches("*/15 * * * *", At(10, 45)));
        Assert.False(ModelRefreshSchedule.CronMatches("*/15 * * * *", At(10, 50)));
        Assert.True(ModelRefreshSchedule.CronMatches("0 9-18 * * 1-5", At(9, 0)));
        Assert.False(ModelRefreshSchedule.CronMatches("0 9-18 * * 1-5", At(19, 0)));
        Assert.True(ModelRefreshSchedule.CronMatches("0,30 * * * *", At(10, 30)));
    }

    [Fact]
    public void Cron_thu_trong_tuan_theo_chuan_0_la_thu_hai()
    {
        Assert.True(ModelRefreshSchedule.CronMatches("0 0 * * 2", At(0, 0)));
        Assert.True(ModelRefreshSchedule.CronMatches("0 0 * * 6", new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.FromHours(7))));
    }

    [Fact]
    public void Validate_bao_loi_cau_hinh_sai()
    {
        Assert.Null(ModelRefreshSchedule.Validate(null));
        Assert.Null(ModelRefreshSchedule.Validate("{\"onSync\":true,\"intervalMinutes\":30}"));

        Assert.NotNull(ModelRefreshSchedule.Validate("{khong-phai-json}"));
        Assert.NotNull(ModelRefreshSchedule.Validate("{\"intervalMinutes\":0}"));
        Assert.NotNull(ModelRefreshSchedule.Validate("{\"cron\":\"0 * * *\"}"));
        Assert.False(ModelRefreshSchedule.HasSchedule(new ModelRefreshPolicy { OnSync = true, OnForm = true }));
    }
}
