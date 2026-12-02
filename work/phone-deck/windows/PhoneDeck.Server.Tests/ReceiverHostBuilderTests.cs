using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class ReceiverHostBuilderTests
{
    [TestMethod]
    public void CreateBuilder_DisablesFileWatchersAndPinsContentRoot()
    {
        var builder = ReceiverHostBuilder.CreateBuilder(Array.Empty<string>());
        var actualRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(builder.Environment.ContentRootPath));
        var expectedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));

        Assert.AreEqual(expectedRoot, actualRoot);
        Assert.IsFalse(
            builder.Configuration.Sources.OfType<FileConfigurationSource>().Any(source => source.ReloadOnChange),
            "接收端不得启用任何 ReloadOnChange 文件监听，避免启动目录异常时持续占用 CPU 与内存");
    }
}
