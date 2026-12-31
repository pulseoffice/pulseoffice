using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PulseOffice.Agent.Transport;
using PulseOffice.Agent.UI;
using PulseOffice.Settings;
using PulseOffice.UI.Controls.Settings;

namespace PulseOffice.Desktop.Composition;

internal sealed class AgentGraph
{
    public ServiceProvider Compose(IServiceProvider shell, IUserDataPaths paths)
    {
        var services = new ServiceCollection();
        services.AddSingleton(shell.GetRequiredService<ILoggerFactory>());
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(shell.GetRequiredService<PulseOffice.Platform.IPrivateFiles>());
        services.AddAgent(paths);
        Forward(services, shell);
        return services.BuildServiceProvider();
    }

    public void Start(IServiceProvider services)
    {
        services.GetRequiredService<IAgentStatusIndicator>().Start();
        services.GetRequiredService<IAgentServerController>().Start();
    }

    public SettingField ConnectionField(IServiceProvider services, SettingEditorContext context) =>
        services.GetRequiredService<AgentConnectionSettingEditor>().Create(context);

    private void Forward(IServiceCollection services, IServiceProvider shell)
    {
        var own = services.Select(service => service.ServiceType).ToHashSet();
        var offered = shell.GetRequiredService<IServiceProviderIsService>();
        foreach (var type in own.Where(type => !type.IsGenericTypeDefinition && offered.IsService(type)).ToList())
        {
            services.RemoveAll(type);
            services.AddSingleton(type, shell.GetRequiredService(type));
        }

        var needed = services
            .Select(service => service.ImplementationType)
            .OfType<Type>()
            .Where(type => !type.IsGenericTypeDefinition)
            .SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .Distinct()
            .Where(type => !own.Contains(type) && !IsOwnList(type, own) && !IsLogger(type) && offered.IsService(type))
            .ToList();
        foreach (var type in needed) services.AddSingleton(type, shell.GetRequiredService(type));
    }

    private bool IsOwnList(Type type, HashSet<Type> own) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>) && own.Contains(type.GetGenericArguments()[0]);

    private bool IsLogger(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ILogger<>);
}
