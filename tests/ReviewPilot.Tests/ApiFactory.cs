using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

/// <summary>
/// Starts the API in memory with fake GitHub settings and no background worker,
/// so these tests can never call the real GitHub.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    // Public example value from GitHub's webhook documentation, not a real secret.
    public const string WebhookSecret = "It's a Secret to Everybody";

    public const string DashboardUrl = "https://dashboard.example";

    public const string DemoOwner = "octo";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("GitHub:WebhookSecret", WebhookSecret);
        builder.UseSetting("GitHub:ClientId", "test-client-id");
        builder.UseSetting("GitHub:ClientSecret", "test-client-secret");
        builder.UseSetting("Dashboard:PublicUrl", DashboardUrl);
        builder.UseSetting("Dashboard:DemoOwner", DemoOwner);
        builder.UseSetting("GitHub:PrivateKey", "not-a-real-key");
        builder.UseSetting("Gemini:ApiKey", "not-a-real-key");
        builder.UseSetting("ConnectionStrings:ReviewPilot", "Host=unused"); // never connected to

        builder.ConfigureTestServices(services =>
        {
            services.Remove(services.Single(s => s.ImplementationType == typeof(ReviewWorker)));

            // The API loads its cookie keys when it starts. From the database that doesn't exist here,
            // that took about 10 seconds per test before it gave up.
            services.Configure<KeyManagementOptions>(options => options.XmlRepository = new KeysInMemory());
        });
    }

    private sealed class KeysInMemory : IXmlRepository
    {
        private readonly List<XElement> _keys = [];

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            lock (_keys)
                return [.. _keys];
        }

        public void StoreElement(XElement element, string friendlyName)
        {
            lock (_keys)
                _keys.Add(element);
        }
    }
}
