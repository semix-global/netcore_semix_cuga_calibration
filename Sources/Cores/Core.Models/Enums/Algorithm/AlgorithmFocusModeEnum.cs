using System.ComponentModel;

namespace Core.Models.Enums.Algorithm;

/// <summary>
/// AlgoCSharp 清晰度评价模式（FocusEngine.EvaluateFocus mode）
/// </summary>
public enum AlgorithmFocusModeEnum
{
    [Description("Variance")]
    Variance,

    [Description("Top Percent Mean")]
    TopPercentMean,

    [Description("Variance Laplacian")]
    VarianceLaplacian,

    [Description("Sum Modified Laplacian")]
    SumModifiedLaplacian,

    [Description("Entropy")]
    Entropy,

    [Description("Tenengrad")]
    Tenengrad,

    [Description("Band Frequency")]
    BandFrequency
}