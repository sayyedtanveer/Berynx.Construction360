using Berynx.Domain.Gst.Policies;

namespace Berynx.Domain.Gst;

public static class M13Rules
{
    public static DateOnly MonthEnd(DateOnly monthStart) => GstFilingPolicy.MonthEnd(monthStart);
    public static void RequireReadyToFile(int blockingErrors) => GstFilingPolicy.RequireReadyToFile(blockingErrors);
    public static int ReadinessPercent(int totalChecks, int passedChecks) =>
        GstFilingPolicy.ReadinessPercent(totalChecks, passedChecks);
}
