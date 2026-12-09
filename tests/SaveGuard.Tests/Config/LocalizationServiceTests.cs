using System.Globalization;
using FluentAssertions;
using SaveGuard.Infrastructure.Localization;
using Xunit;

namespace SaveGuard.Tests.Config;

public sealed class LocalizationServiceTests
{
    [Fact]
    public void Apply_System_RestoresLanguageCapturedAtServiceCreation()
    {
        var originalUiCulture = CultureInfo.CurrentUICulture;
        var originalDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");

            var service = new LocalizationService();

            service.Apply("en");
            service.CurrentLanguage.Should().Be("en");

            service.Apply("System");
            service.CurrentLanguage.Should().Be("ru");
            service["TestNotificationTitle"].Should().Be("SaveGuard — проверка");
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalUiCulture;
            CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUiCulture;
        }
    }
}
