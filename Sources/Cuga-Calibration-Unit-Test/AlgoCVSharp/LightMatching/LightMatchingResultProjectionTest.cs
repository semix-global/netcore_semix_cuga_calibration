using AwesomeAssertions;
using Core.Algorithm.Models.LightMatching;
using Net.Utilities.Models.Geometries;

namespace CugaCalibrationUnitTest.LightMatching;

/// <summary>
/// LightMatchingResult 消费层投影测试: 校验 patch 矩形, patch 中心与采样框的整数坐标映射.
/// </summary>
public class LightMatchingResultProjectionTest
{
    private static LightMatchingResult CreateResult() => new() { PatchSize = 11 };

    /// <summary>
    /// patch 中心使用整数除法 corner + PatchSize / 2, 与 RectI.Center 的奇数边长偏 1 行为不同.
    /// </summary>
    [Fact]
    public void ToPatchCenter_WithOddPatchSize_ShouldUseIntegerDivision()
    {
        var result = CreateResult();
        var corner = new PointI(10, 20);

        var center = result.ToPatchCenter(corner);

        center.X.Should().Be(15);
        center.Y.Should().Be(25);

        // 对照: RectI.Center 对宽 11 取整会偏 1, 所以不能用于 patch 中心
        var patchRect = result.ToPatchRect(corner);
        patchRect.Center.X.Should().Be(16);
        patchRect.Center.Y.Should().Be(26);
    }

    /// <summary>
    /// 采样框以 patch 中心为中心, X/Y 为左上角, 右下角不含.
    /// </summary>
    [Fact]
    public void ToSampleRect_ShouldCenterOnPatchCenter()
    {
        var result = CreateResult();

        var rect = result.ToSampleRect(new PointI(10, 20), 3);

        rect.X.Should().Be(14);
        rect.Y.Should().Be(24);
        rect.Width.Should().Be(3);
        rect.Height.Should().Be(3);
    }

    /// <summary>
    /// 采样边长为偶数或非正数时抛出参数异常, 避免静默产生偏心采样框.
    /// </summary>
    [Fact]
    public void ToSampleRect_WithInvalidSize_ShouldThrow()
    {
        var result = CreateResult();

        var evenAction = () => result.ToSampleRect(new PointI(10, 20), 4);
        var zeroAction = () => result.ToSampleRect(new PointI(10, 20), 0);

        evenAction.Should().Throw<ArgumentOutOfRangeException>();
        zeroAction.Should().Throw<ArgumentOutOfRangeException>();
    }
}