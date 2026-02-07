using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LisService;

public class Program
{
    public static void Main(string[] args)
    {
        var host = Host.CreateDefaultBuilder(args)
            .ConfigureServices((ctx, services) =>
            {
                services.AddHostedService<Services.SerialPortService>();
                services.Configure<Services.ServiceOptions>(ctx.Configuration.GetSection("ServiceOptions"));
            })
            .UseWindowsService()
            .ConfigureLogging(logging => logging.AddConsole())
            .Build();

        host.Run();
    }
}
