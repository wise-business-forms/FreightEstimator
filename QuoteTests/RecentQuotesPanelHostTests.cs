using System.Configuration;
using System.Data.SqlClient;
using AuthenticationServer.Models;
using AuthenticationServer.Models.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FreightEstimator.QuoteTests
{
    /// <summary>The dev-only Recent Quotes panel on the hosted Plant page (Development environment, the FreightEstimator test database).</summary>
    public class RecentQuotesPanelHostTests
    {
        private WebApplicationFactory<Program> _factory;
        private bool _addedConsumer;
        private Guid _quoteId;

        private static SqlConnection Open()
        {
            var conn = new SqlConnection(ConfigurationManager.ConnectionStrings["FreightEstimator"].ConnectionString);
            conn.Open();
            return conn;
        }

        [SetUp]
        public void SetUp()
        {
            SandboxGuard.Require();
            using (var conn = Open())
            using (var cmd = new SqlCommand(
                "IF NOT EXISTS (SELECT 1 FROM dbo.Consumer WHERE Name = 'WAFE') BEGIN " +
                "INSERT dbo.Consumer (Name, ApiKeyHash) VALUES ('WAFE', HASHBYTES('SHA2_256', CONVERT(VARCHAR(36), NEWID()))); SELECT 1 END ELSE SELECT 0", conn))
                _addedConsumer = (int)cmd.ExecuteScalar() == 1;
            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        }

        [TearDown]
        public void TearDown()
        {
            _factory.Dispose();
            AuthenticationServer.Models.Configuration.ConnectionStringSource = null;
            using (var conn = Open())
            {
                using (var cmd = new SqlCommand("DELETE dbo.Quote WHERE QuoteId = @q", conn))
                {
                    cmd.Parameters.AddWithValue("@q", _quoteId);
                    cmd.ExecuteNonQuery();
                }
                if (_addedConsumer)
                    using (var cmd = new SqlCommand("DELETE dbo.Consumer WHERE Name = 'WAFE'", conn))
                        cmd.ExecuteNonQuery();
            }
        }

        [Test]
        public async Task InDevelopmentThePlantPageListsARecentQuoteThatCarriesItsFormValues()
        {
            _quoteId = Guid.NewGuid();
            Assert.That(QuoteLog.RecordPlantPage(new Shipment { QuoteId = _quoteId, PlantId = "ALP", Address = "77 Panel Test Rd", City = "Anytown", State_selection = "PA", Zip = "15201", number_of_packages = 2, package_weight = 10 }), Is.True);

            string html = await _factory.CreateClient().GetStringAsync("/Plant/Index?loc=ALP");

            Assert.That(html, Does.Contain("Recent Quotes (dev)"));
            Assert.That(html, Does.Contain("77 Panel Test Rd"));
            Assert.That(html, Does.Contain("data-fields=\"{&quot;Address&quot;:&quot;77 Panel Test Rd&quot;"));
        }

        [Test]
        public async Task ANewPlantsPanelHasNoQuotesFromAnotherPlant()
        {
            _quoteId = Guid.NewGuid();
            Assert.That(QuoteLog.RecordPlantPage(new Shipment { QuoteId = _quoteId, PlantId = "ALP", Address = "88 Other Plant Rd", City = "Anytown", State_selection = "PA", Zip = "15201", number_of_packages = 1, package_weight = 5 }), Is.True);

            string html = await _factory.CreateClient().GetStringAsync("/Plant/Index?loc=BUT");

            Assert.That(html, Does.Not.Contain("88 Other Plant Rd"));
        }
    }
}
