using Berynx.Domain.Quality.Policies;

namespace Berynx.Domain.Quality;

public static class M19Rules
{
    public const string ReviewRequired = QualityPolicy.ReviewRequired;
    public const string Scheduled = QualityPolicy.Scheduled;
    public const string Pass = QualityPolicy.Pass;
    public const string Fail = QualityPolicy.Fail;

    public static DateTimeOffset DueAt(DateTimeOffset castAt, int testAgeDays) =>
        QualityPolicy.DueAt(castAt, testAgeDays);

    public static string Evaluate(decimal strengthMpa, decimal? thresholdMpa) =>
        QualityPolicy.Evaluate(strengthMpa, thresholdMpa);

    public static string NormalizeMaterialType(string? materialType) =>
        QualityPolicy.NormalizeMaterialType(materialType);

    public static string NormalizeGrade(string? grade) =>
        QualityPolicy.NormalizeGrade(grade);

    public static void ValidateCriteria(string materialType, string grade, int ageDays, decimal threshold, string reference, string reason) =>
        QualityPolicy.ValidateCriteria(materialType, grade, ageDays, threshold, reference, reason);

    public static string RecomputeSampleStatus(IEnumerable<M19QualityTest> tests) =>
        QualityPolicy.RecomputeSampleStatus(tests);

    public static bool IsActiveDispute(string status) =>
        QualityPolicy.IsActiveDispute(status);
}
