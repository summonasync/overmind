namespace Overmind.Core;

public static class EstimateChangeNote
{
    public static string For(string from, string to, string estimatedBy) => to switch
    {
        EstimateVocabulary.NoEstimate => $"estimate cleared (was {from}) by {estimatedBy}",
        _ when from == EstimateVocabulary.NoEstimate => $"estimate set: {to} by {estimatedBy}",
        _ => $"estimate updated: {from} → {to} by {estimatedBy}"
    };
}
