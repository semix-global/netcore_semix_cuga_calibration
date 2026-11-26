using algocv_sharp;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.BestFocus;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Interfaces.LightMatching;
using Core.Algorithm.Interfaces.PixelSize;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Interfaces.TemplateMatch;
using Core.Algorithm.Interfaces.YPixelSize;
using Core.Models.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Models.Enums.Loggings;
using System.IO;
using Constants = Net.Utilities.Models.Constants;

namespace Core.Algorithm.Implements;

[IOCAppService(ServiceType = typeof(IAlgorithmEngines), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton, IOCEnvironmentEnum = IOCEnvironmentEnum.Development | IOCEnvironmentEnum.Production | IOCEnvironmentEnum.Staging)]
public sealed class AlgorithmEngines(IServiceProvider serviceProvider) : IAlgorithmEngines
{
    public void InitialAlgorithmEngine(string algorithmLogDirectory, LogLevelEnum logLevel)
    {
        AlgoCv.InitAlgoCv(
            Path.Combine(algorithmLogDirectory, Constants.DateTimeFormat),
            logLevel.ToAlgorithmLogLevel(),
            0f,
            0f);
        AlgoCv.CheckStructSize();
    }

    public ITemplateMatchEngine TemplateMatch(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<ITemplateMatchEngine>(engine);

    public IBestFocusEngine BestFocus(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<IBestFocusEngine>(engine);

    public IYPixelSizeEngine YPixelSize(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<IYPixelSizeEngine>(engine);

    public IPixelSizeEngine PixelSize(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<IPixelSizeEngine>(engine);

    public IFocusEngine Focus(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<IFocusEngine>(engine);

    public IROOSEngine ROOS(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<IROOSEngine>(engine);

    public ILightMatchingEngine LightMatching(AlgorithmEngineTypeEnum engine) => serviceProvider.GetRequiredKeyedService<ILightMatchingEngine>(engine);
}