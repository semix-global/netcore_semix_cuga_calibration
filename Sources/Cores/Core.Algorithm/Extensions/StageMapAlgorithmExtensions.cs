using CommunityToolkit.Diagnostics;
using Core.Models.Models.Common.StageMap;
using MathNet.Numerics;
using Net.Utilities.Calibration;
using Net.Utilities.Models.Extensions;
using Net.Utilities.Models.Geometries;
using Python.Runtime;

namespace Core.Algorithm.Extensions;

public static class StageMapAlgorithmExtensions
{
    private static readonly string ClosedLoopCalibrationPythonScript = AssemblyHelper.GetEmbeddedResource("Assets.Python.closed_loop_calibration.py");

    extension(StageMap @this)
    {
        #region 算法

        public void CalculateErrorMatrix()
        {
            using var _ = Py.GIL();
            using var module = PyModule.FromString("closed_loop_calibration", ClosedLoopCalibrationPythonScript);
            using var process = module.GetAttr("process_first_measurement");

            using var pyResidual = @this.ToPythonErrorMatrix();
            using var pyDesiredPositions = @this.ToPythonIdealMatrix();
            using var pyMask = @this.ToPythonIsMatchMatrix();
            using var pyFillValue = 0d.ToPython();
            using var result = process.Invoke(pyResidual, pyDesiredPositions, pyMask, pyFillValue);

            using var pyErrorMatrix = Guard.IsNotNullAndReturn(result[0]);
            using var pyAffine = Guard.IsNotNullAndReturn(result[1]);
            using var pyRotation = Guard.IsNotNullAndReturn(pyAffine[0]);
            using var pyGantry = Guard.IsNotNullAndReturn(pyAffine[1]);
            using var pyScale = Guard.IsNotNullAndReturn(pyAffine[2]);
            using var pyScaleX = Guard.IsNotNullAndReturn(pyScale[0]);
            using var pyScaleY = Guard.IsNotNullAndReturn(pyScale[1]);

            @this.ApplyPythonErrorMatrix(pyErrorMatrix);
            @this.AlignmentErrorAngle = pyRotation.As<double>();
            @this.GantryErrorAngle = pyGantry.As<double>();
            @this.XScale = pyScaleX.As<double>();
            @this.YScale = pyScaleY.As<double>();
        }

        public bool CanRepeatAndCalculateErrorMatrix(IReadOnlyList<StageMap> historyStageMaps, int stageMapRepeatTimes)
        {
            Guard.IsNotEmpty(historyStageMaps);

            using var _ = Py.GIL();
            using var module = PyModule.FromString("closed_loop_calibration", ClosedLoopCalibrationPythonScript);
            using var process = module.GetAttr("process_stage2_residuals");

            using var pyResiduals = new PyList();
            using var pyMasks = new PyList();
            foreach (var stageMap in historyStageMaps)
            {
                using var pyResidual = stageMap.ToPythonErrorMatrix();
                using var pyMask = stageMap.ToPythonIsMatchMatrix();

                pyResiduals.Append(pyResidual);
                pyMasks.Append(pyMask);
            }

            using var pyDesiredPositions = @this.ToPythonIdealMatrix();
            using var pyTargetValidCount = stageMapRepeatTimes.ToPython();
            using var result = process.Invoke(pyResiduals, pyDesiredPositions, pyTargetValidCount, pyMasks);

            using var pyNeedMoreMeasurement = Guard.IsNotNullAndReturn(result[0]);
            using var pyResidualTable = Guard.IsNotNullAndReturn(result[1]);
            using var pyStage2ValidMask = Guard.IsNotNullAndReturn(result[2]);

            var needMoreMeasurement = pyNeedMoreMeasurement.As<bool>();

            @this.ApplyPythonErrorMatrix(pyResidualTable);
            @this.ApplyPythonIsMatchMatrix(pyStage2ValidMask);

            return needMoreMeasurement == false;
        }

        public void MergeErrorMatrix(StageMap residualStageMap, int stageMapTemplateCount)
        {
            using var _ = Py.GIL();
            using var module = PyModule.FromString("closed_loop_calibration", ClosedLoopCalibrationPythonScript);
            using var combine = module.GetAttr("combine_correction_tables");

            // 阶段 1 mask 表示初始修正值的来源, 阶段 2 mask 表示残差是否可参与合并.
            using var pyInitialCorrection = @this.ToPythonErrorMatrix();
            using var pyResidualTable = residualStageMap.ToPythonErrorMatrix();
            using var pyStage1Mask = @this.ToPythonIsMatchMatrix();
            using var pyStage2ValidMask = residualStageMap.ToPythonIsMatchMatrix();
            using var pyXGroupSize = stageMapTemplateCount.ToPython();
            using var result = combine.Invoke(pyInitialCorrection, pyResidualTable, pyStage1Mask, pyStage2ValidMask, pyXGroupSize);

            using var pyFinalCorrection = Guard.IsNotNullAndReturn(result[0]);
            using var pyInterpolationMask = Guard.IsNotNullAndReturn(result[1]);

            @this.ApplyPythonErrorMatrix(pyFinalCorrection);
            @this.ApplyPythonIsMatchMatrix(pyInterpolationMask);
        }

        public Vector[][] InterpolateErrors(Point[][] targetPoints, Circle targetCircle)
        {
            var (yLength, xLength) = targetPoints.GetYXLength();
            bool[][] targetMask = [.. targetPoints.Select(xs => new bool[xs.Length])];
            for (var y = 0; y < yLength; y++)
            {
                for (var x = 0; x < xLength; x++)
                {
                    targetMask[y][x] = targetCircle.Contains(targetPoints[y][x]);
                }
            }

            using var _ = Py.GIL();
            using var module = PyModule.FromString("closed_loop_calibration", ClosedLoopCalibrationPythonScript);
            using var interpolate = module.GetAttr("interpolate_residual_table");
            using var pyResidualTable = @this.ToPythonErrorMatrix();
            using var pyDesiredPositions = @this.ToPythonIdealMatrix();
            using var pyTargetPositions = PythonHelper.ToPythonPointMatrix(targetPoints);
            using var pySourceMask = @this.ToPythonIsMatchMatrix();
            using var pyTargetMask = PythonHelper.ToPythonBooleanMatrix(targetMask);
            using var result = interpolate.Invoke(pyResidualTable, pyDesiredPositions, pyTargetPositions, pySourceMask, pyTargetMask);

            return PythonHelper.ToVectorMatrix(result, yLength, xLength);
        }

        /// <summary>
        /// 将暗场地图和明场地图融合到覆盖双方网格点的标准网格.
        /// </summary>
        /// <param name="bfStageMap">参与融合的明场地图.</param>
        /// <param name="overlapThreshold">重叠区域允许的最大差异, 单位为 um.</param>
        /// <param name="windowSize">融合后沿行滚动拟合的窗口列数, 必须为不小于 3 的奇数.</param>
        /// <returns>融合后的地图. 重叠差异超过阈值或双方无共同支持点时抛出异常.</returns>
        public StageMap Expand(StageMap bfStageMap, double overlapThreshold, int windowSize)
        {
            Guard.IsGreaterThanOrEqualTo(overlapThreshold, 0d);
            Guard.IsTrue(windowSize >= 3 && windowSize % 2 == 1, "Window size must be an odd integer greater than or equal to 3.");

            var (dfYLength, dfXLength) = @this.IdealMatrix.GetYXLength();
            Guard.IsGreaterThan(dfYLength, 1);
            Guard.IsGreaterThan(dfXLength, 1);

            var xStep = (@this.IdealMatrix[0][^1].X - @this.IdealMatrix[0][0].X) / (dfXLength - 1);
            var yStep = (@this.IdealMatrix[^1][0].Y - @this.IdealMatrix[0][0].Y) / (dfYLength - 1);
            var baseX = @this.IdealMatrix[0][0].X;
            var baseY = @this.IdealMatrix[0][0].Y;
            Guard.IsGreaterThan(xStep, 0d);
            Guard.IsGreaterThan(yStep, 0d);

            var endX = baseX + (dfXLength - 1) * xStep;
            var endY = baseY + (dfYLength - 1) * yStep;

            var bfIdealPoints = bfStageMap.IdealMatrix.SelectMany(xs => xs).ToArray();
            Guard.IsNotEmpty(bfIdealPoints);
            var minX = bfIdealPoints.Min(point => point.X);
            var maxX = bfIdealPoints.Max(point => point.X);
            var minY = bfIdealPoints.Min(point => point.Y);
            var maxY = bfIdealPoints.Max(point => point.Y);

            var minXCount = (int)Math.Max(0d, Math.Ceiling((baseX - minX) / xStep));
            var maxXCount = (int)Math.Max(0d, Math.Ceiling((maxX - endX) / xStep));
            var minYCount = (int)Math.Max(0d, Math.Ceiling((baseY - minY) / yStep));
            var maxYCount = (int)Math.Max(0d, Math.Ceiling((maxY - endY) / yStep));

            var xLength = dfXLength + minXCount + maxXCount;
            var yLength = dfYLength + minYCount + maxYCount;
            var darkFieldStartPoint = new Point(baseX, baseY);

            var idealMatrix = new Point[yLength][];
            var errorMatrix = new Vector[yLength][];
            var isInWaferMatrix = new bool[yLength][];
            var isMatchMatrix = new bool[yLength][];
            for (var y = 0; y < yLength; y++)
            {
                idealMatrix[y] = new Point[xLength];
                errorMatrix[y] = new Vector[xLength];
                isInWaferMatrix[y] = new bool[xLength];
                isMatchMatrix[y] = new bool[xLength];
                for (var x = 0; x < xLength; x++)
                {
                    idealMatrix[y][x] = darkFieldStartPoint + new Vector((x - minXCount) * xStep, (y - minYCount) * yStep);
                }
            }

            var result = new StageMap
            {
                IdealMatrix = idealMatrix,
                ErrorMatrix = errorMatrix,
                IsInWaferMatrix = isInWaferMatrix,
                IsMatchMatrix = isMatchMatrix
            };

            using var _ = Py.GIL();
            using var module = PyModule.FromString("closed_loop_calibration", ClosedLoopCalibrationPythonScript);
            using var fuse = module.GetAttr("fuse_stage_maps");
            using var pyDFMap = @this.ToPythonErrorMatrix();
            using var pyDFPositions = @this.ToPythonIdealMatrix();
            using var pyDFMask = @this.ToPythonIsMatchMatrix();
            using var pyBFMap = bfStageMap.ToPythonErrorMatrix();
            using var pyBFPositions = bfStageMap.ToPythonIdealMatrix();
            using var pyBFMask = bfStageMap.ToPythonIsMatchMatrix();
            using var pyTargetPositions = PythonHelper.ToPythonPointMatrix(idealMatrix);
            using var pyOverlapThreshold = overlapThreshold.ToPython();
            using var pyWindowSize = windowSize.ToPython();
            using var pyAddGantrySlope = true.ToPython();
            using var pyDFAffine = @this.ToPythonAffine();
            using var pyBFAffine = bfStageMap.ToPythonAffine();
            using var fuseResult = fuse.Invoke(
                pyDFMap,
                pyDFPositions,
                pyDFMask,
                pyBFMap,
                pyBFPositions,
                pyBFMask,
                pyTargetPositions,
                pyOverlapThreshold,
                pyWindowSize,
                pyAddGantrySlope,
                pyDFAffine,
                pyBFAffine);

            using var pyFused = Guard.IsNotNullAndReturn(fuseResult[0]);
            using var pyCoverage = Guard.IsNotNullAndReturn(fuseResult[1]);
            using var pyDiagnostic = Guard.IsNotNullAndReturn(fuseResult[2]);
            using var pyStatusCode = Guard.IsNotNullAndReturn(pyDiagnostic[0]);
            var statusCode = pyStatusCode.As<int>();
            if (statusCode == 1)
            {
                using var pyExceedCount = Guard.IsNotNullAndReturn(pyDiagnostic[3]);
                using var pyMaxVector = Guard.IsNotNullAndReturn(pyDiagnostic[7]);

                ThrowHelper.ThrowInvalidOperationException($"DF and BF overlap difference exceeds {overlapThreshold} um. Exceed count: {pyExceedCount.As<int>()}, max vector: {pyMaxVector.As<double>()} um.");
            }

            if (statusCode == 2) ThrowHelper.ThrowInvalidOperationException("DF and BF stage maps have no overlapping supported nodes. Check scan coverage or stage coordinates before fusion.");

            result.ApplyPythonErrorMatrix(pyFused);
            result.ApplyPythonIsMatchMatrix(pyCoverage);

            for (var y = 0; y < yLength; y++)
            {
                for (var x = 0; x < xLength; x++)
                {
                    result.IsInWaferMatrix[y][x] = result.IsMatchMatrix[y][x];
                }
            }

            return result;
        }

        private PyList ToPythonIdealMatrix() => PythonHelper.ToPythonPointMatrix(@this.IdealMatrix);

        private PyList ToPythonErrorMatrix() => PythonHelper.ToPythonVectorMatrix(@this.ErrorMatrix);

        private PyList ToPythonIsMatchMatrix() => PythonHelper.ToPythonBooleanMatrix(@this.IsMatchMatrix);

        private PyList ToPythonAffine()
        {
            var affine = new PyList();
            using var pyRotation = @this.AlignmentErrorAngle.ToPython();
            using var pyGantry = @this.GantryErrorAngle.ToPython();
            affine.Append(pyRotation);
            affine.Append(pyGantry);

            using var pyScale = new PyList();
            using var pyScaleX = @this.XScale.ToPython();
            using var pyScaleY = @this.YScale.ToPython();
            pyScale.Append(pyScaleX);
            pyScale.Append(pyScaleY);
            affine.Append(pyScale);

            return affine;
        }

        private void ApplyPythonErrorMatrix(PyObject pyValues)
        {
            var (yLength, xLength) = @this.ErrorMatrix.GetYXLength();

            var vectorMatrix = PythonHelper.ToVectorMatrix(pyValues, yLength, xLength);

            for (var y = 0; y < yLength; y++)
            {
                for (var x = 0; x < xLength; x++)
                {
                    @this.ErrorMatrix[y][x] = vectorMatrix[y][x];
                }
            }
        }

        private void ApplyPythonIsMatchMatrix(PyObject pyValues)
        {
            var (yLength, xLength) = @this.ErrorMatrix.GetYXLength();

            var boolMatrix = PythonHelper.ToBoolMatrix(pyValues, yLength, xLength);

            for (var y = 0; y < yLength; y++)
            {
                for (var x = 0; x < xLength; x++)
                {
                    @this.IsMatchMatrix[y][x] = boolMatrix[y][x];
                }
            }
        }

        #endregion

        #region Mapper

        public StageMapErrorDTO InterpolateErrorsAdaptTo(Circle targetCircle)
        {
            var (yLength, xLength) = @this.IdealMatrix.GetYXLength();

            var xStep = (@this.IdealMatrix[0][^1].X - @this.IdealMatrix[0][0].X) / (xLength - 1);
            var yStep = (@this.IdealMatrix[^1][0].Y - @this.IdealMatrix[0][0].Y) / (yLength - 1);
            var startPoint = new Point(@this.IdealMatrix[0][0].X, @this.IdealMatrix[0][0].Y);

            Guard.IsGreaterThan(xStep, 0d);
            Guard.IsGreaterThan(yStep, 0d);

            var points = new Point[yLength][];
            for (var y = 0; y < yLength; y++)
            {
                points[y] = new Point[xLength];
                for (var x = 0; x < xLength; x++)
                {
                    points[y][x] = startPoint + new Vector(x * xStep, y * yStep);
                }
            }

            var errors = @this.InterpolateErrors(points, targetCircle);

            return new StageMapErrorDTO
            (
                0,
                points[0][0].X,
                points[0][0].Y,
                xStep,
                yStep,
                [
                    .. Generate.LinearRangeInt32(0, yLength - 1)
                        .Select(y => new StageMapErrorYDTO
                        (
                            y,
                            [
                                .. Generate.LinearRangeInt32(0, xLength - 1)
                                    .Select(x => new StageMapErrorXDTO
                                    (
                                        x,
                                        errors[y][x]
                                    ))
                            ]
                        ))
                ]
            );
        }

        #endregion
    }
}