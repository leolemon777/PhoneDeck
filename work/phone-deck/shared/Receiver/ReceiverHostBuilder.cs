using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

/// <summary>
/// 接收端统一的 WebApplication 构建入口（Windows 与 macOS 共用）：
/// 1. 显式关闭 hostBuilder:reloadConfigOnChange（覆盖 DOTNET_/ASPNETCORE_ 环境变量与全部 FileConfigurationSource），
///    防止 ASP.NET Core 为未使用的 appsettings.json 注册递归 FileSystemWatcher / macOS FSEvents；
/// 2. 固定 ContentRootPath 为 AppContext.BaseDirectory，避免 macOS launchd 或 Windows 开机任务以 "/" 或 System32
///    为工作目录启动时，把整个系统目录当作内容根目录监听，导致 CPU 飙升与 GB 级内存泄漏。
/// </summary>
internal static class ReceiverHostBuilder
{
    internal const string DotnetReloadEnvVar = "DOTNET_hostBuilder__reloadConfigOnChange";
    internal const string AspNetCoreReloadEnvVar = "ASPNETCORE_hostBuilder__reloadConfigOnChange";

    internal static WebApplicationBuilder CreateBuilder(string[] args)
    {
        Environment.SetEnvironmentVariable(DotnetReloadEnvVar, "false");
        Environment.SetEnvironmentVariable(AspNetCoreReloadEnvVar, "false");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });
        foreach (var source in builder.Configuration.Sources)
        {
            if (source is FileConfigurationSource fileSource && fileSource.ReloadOnChange)
            {
                fileSource.ReloadOnChange = false;
            }
        }
        return builder;
    }
}
